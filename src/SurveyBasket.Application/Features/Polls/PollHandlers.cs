using FluentValidation;
using Mapster;
using Microsoft.Extensions.Caching.Hybrid;
using SurveyBasket.Application.Abstractions.Messaging;
using SurveyBasket.Application.Features.Polls.Contracts;
using SurveyBasket.Domain.Abstractions;
using SurveyBasket.Domain.Entities;
using SurveyBasket.Domain.Errors;
using SurveyBasket.Domain.Repositories;

namespace SurveyBasket.Application.Features.Polls;

public static class PollCacheKeys
{
    public const string CurrentPollsTag = "polls-current";
    public static string CurrentPolls(DateOnly today) => $"polls:current:{today:yyyy-MM-dd}";
}

public sealed record GetAllPollsQuery : IQuery<IReadOnlyList<PollResponse>>;

internal sealed class GetAllPollsQueryHandler(IPollRepository pollRepository)
    : IQueryHandler<GetAllPollsQuery, IReadOnlyList<PollResponse>>
{
    public async Task<Result<IReadOnlyList<PollResponse>>> Handle(GetAllPollsQuery request, CancellationToken cancellationToken)
    {
        var polls = await pollRepository.GetAllReadOnlyAsync(cancellationToken);
        var response = polls.Adapt<IReadOnlyList<PollResponse>>();
        return Result.Success(response);
    }
}

public sealed record GetCurrentPollsQuery : IQuery<IReadOnlyList<PollResponse>>;

internal sealed class GetCurrentPollsQueryHandler(
    IPollRepository pollRepository,
    HybridCache cache)
    : IQueryHandler<GetCurrentPollsQuery, IReadOnlyList<PollResponse>>
{
    public async Task<Result<IReadOnlyList<PollResponse>>> Handle(GetCurrentPollsQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var response = await cache.GetOrCreateAsync(
            PollCacheKeys.CurrentPolls(today),
            async ct =>
            {
                var activePolls = await pollRepository.GetCurrentActiveAsync(today, ct);
                return activePolls.Adapt<IReadOnlyList<PollResponse>>();
            },
            tags: [PollCacheKeys.CurrentPollsTag],
            cancellationToken: cancellationToken);

        return Result.Success(response);
    }
}

public sealed record GetPollByIdQuery(int Id) : IQuery<PollResponse>;

internal sealed class GetPollByIdQueryHandler(IPollRepository pollRepository)
    : IQueryHandler<GetPollByIdQuery, PollResponse>
{
    public async Task<Result<PollResponse>> Handle(GetPollByIdQuery request, CancellationToken cancellationToken)
    {
        var poll = await pollRepository.GetByIdAsync(request.Id, cancellationToken);
        if (poll is null)
        {
            return Result.Failure<PollResponse>(PollErrors.NotFound);
        }

        return Result.Success(poll.Adapt<PollResponse>());
    }
}

public sealed record CreatePollCommand(
    string Title,
    string Summary,
    DateOnly StartsAt,
    DateOnly EndsAt) : ICommand<PollResponse>;

public sealed class CreatePollCommandValidator : AbstractValidator<CreatePollCommand>
{
    public CreatePollCommandValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Title is required.")
            .Length(3, 100).WithMessage("Title must be between 3 and 100 characters.");

        RuleFor(x => x.Summary)
            .NotEmpty().WithMessage("Summary is required.")
            .Length(3, 1500).WithMessage("Summary must be between 3 and 1500 characters.");

        RuleFor(x => x.StartsAt)
            .GreaterThanOrEqualTo(_ => DateOnly.FromDateTime(DateTime.UtcNow))
            .WithMessage("Start date must be today (UTC) or in the future.");

        RuleFor(x => x.EndsAt)
            .GreaterThanOrEqualTo(x => x.StartsAt)
            .WithMessage("End date must be on or after start date.");
    }
}

internal sealed class CreatePollCommandHandler(
    IPollRepository pollRepository,
    IUnitOfWork unitOfWork,
    HybridCache cache)
    : ICommandHandler<CreatePollCommand, PollResponse>
{
    public async Task<Result<PollResponse>> Handle(CreatePollCommand request, CancellationToken cancellationToken)
    {
        if (await pollRepository.ExistsByTitleAsync(request.Title, null, cancellationToken))
        {
            return Result.Failure<PollResponse>(PollErrors.DuplicatedTitle);
        }

        var poll = new Poll
        {
            Title = request.Title.Trim(),
            Summary = request.Summary.Trim(),
            StartsAt = request.StartsAt,
            EndsAt = request.EndsAt
        };

        await pollRepository.AddAsync(poll, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(PollCacheKeys.CurrentPollsTag, cancellationToken);

        return Result.Success(poll.Adapt<PollResponse>());
    }
}

public sealed record UpdatePollCommand(
    int Id,
    string Title,
    string Summary,
    DateOnly StartsAt,
    DateOnly EndsAt) : ICommand;

public sealed class UpdatePollCommandValidator : AbstractValidator<UpdatePollCommand>
{
    public UpdatePollCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Title is required.")
            .Length(3, 100).WithMessage("Title must be between 3 and 100 characters.");

        RuleFor(x => x.Summary)
            .NotEmpty().WithMessage("Summary is required.")
            .Length(3, 1500).WithMessage("Summary must be between 3 and 1500 characters.");

        RuleFor(x => x.EndsAt)
            .GreaterThanOrEqualTo(x => x.StartsAt)
            .WithMessage("End date must be on or after start date.");
    }
}

internal sealed class UpdatePollCommandHandler(
    IPollRepository pollRepository,
    IUnitOfWork unitOfWork,
    HybridCache cache)
    : ICommandHandler<UpdatePollCommand>
{
    public async Task<Result> Handle(UpdatePollCommand request, CancellationToken cancellationToken)
    {
        var poll = await pollRepository.GetByIdAsync(request.Id, cancellationToken);
        if (poll is null)
        {
            return Result.Failure(PollErrors.NotFound);
        }

        if (await pollRepository.ExistsByTitleAsync(request.Title, request.Id, cancellationToken))
        {
            return Result.Failure(PollErrors.DuplicatedTitle);
        }

        poll.Update(request.Title.Trim(), request.Summary.Trim(), request.StartsAt, request.EndsAt);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(PollCacheKeys.CurrentPollsTag, cancellationToken);

        return Result.Success();
    }
}

public sealed record DeletePollCommand(int Id) : ICommand;

internal sealed class DeletePollCommandHandler(
    IPollRepository pollRepository,
    HybridCache cache)
    : ICommandHandler<DeletePollCommand>
{
    public async Task<Result> Handle(DeletePollCommand request, CancellationToken cancellationToken)
    {
        var deleted = await pollRepository.DeleteByIdAsync(request.Id, cancellationToken);
        if (!deleted)
        {
            return Result.Failure(PollErrors.NotFound);
        }

        await cache.RemoveByTagAsync(PollCacheKeys.CurrentPollsTag, cancellationToken);
        return Result.Success();
    }
}

public sealed record TogglePollPublishCommand(int Id) : ICommand;

internal sealed class TogglePollPublishCommandHandler(
    IPollRepository pollRepository,
    IUnitOfWork unitOfWork,
    HybridCache cache)
    : ICommandHandler<TogglePollPublishCommand>
{
    public async Task<Result> Handle(TogglePollPublishCommand request, CancellationToken cancellationToken)
    {
        var poll = await pollRepository.GetByIdAsync(request.Id, cancellationToken);
        if (poll is null)
        {
            return Result.Failure(PollErrors.NotFound);
        }

        poll.TogglePublish();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(PollCacheKeys.CurrentPollsTag, cancellationToken);

        return Result.Success();
    }
}
