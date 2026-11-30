using FluentValidation;
using Mapster;
using Microsoft.Extensions.Caching.Hybrid;
using SurveyBasket.Application.Abstractions.Messaging;
using SurveyBasket.Application.Features.Questions.Contracts;
using SurveyBasket.Domain.Abstractions;
using SurveyBasket.Domain.Entities;
using SurveyBasket.Domain.Errors;
using SurveyBasket.Domain.Repositories;

namespace SurveyBasket.Application.Features.Questions;

public static class QuestionCacheKeys
{
    public static string AvailableQuestions(int pollId) => $"polls:{pollId}:available-questions";
}

public sealed record GetQuestionsQuery(int PollId, string? SearchTerm = null)
    : IQuery<IReadOnlyList<QuestionResponse>>;

internal sealed class GetQuestionsQueryHandler(
    IPollRepository pollRepository,
    IQuestionRepository questionRepository)
    : IQueryHandler<GetQuestionsQuery, IReadOnlyList<QuestionResponse>>
{
    public async Task<Result<IReadOnlyList<QuestionResponse>>> Handle(GetQuestionsQuery request, CancellationToken cancellationToken)
    {
        if (!await pollRepository.AnyAsync(p => p.Id == request.PollId, cancellationToken))
        {
            return Result.Failure<IReadOnlyList<QuestionResponse>>(PollErrors.NotFound);
        }

        var questions = await questionRepository.GetByPollIdReadOnlyAsync(request.PollId, request.SearchTerm, cancellationToken);
        return Result.Success(questions.Adapt<IReadOnlyList<QuestionResponse>>());
    }
}

public sealed record GetQuestionByIdQuery(int PollId, int QuestionId) : IQuery<QuestionResponse>;

internal sealed class GetQuestionByIdQueryHandler(IQuestionRepository questionRepository)
    : IQueryHandler<GetQuestionByIdQuery, QuestionResponse>
{
    public async Task<Result<QuestionResponse>> Handle(GetQuestionByIdQuery request, CancellationToken cancellationToken)
    {
        var question = await questionRepository.GetByIdWithAnswersAsync(
            request.PollId,
            request.QuestionId,
            asTracking: false,
            cancellationToken);

        if (question is null)
        {
            return Result.Failure<QuestionResponse>(QuestionErrors.NotFound);
        }

        return Result.Success(question.Adapt<QuestionResponse>());
    }
}

public sealed record CreateQuestionCommand(
    int PollId,
    string Content,
    IReadOnlyList<string> Answers) : ICommand<QuestionResponse>;

public sealed class CreateQuestionCommandValidator : AbstractValidator<CreateQuestionCommand>
{
    public CreateQuestionCommandValidator()
    {
        RuleFor(x => x.PollId).GreaterThan(0);

        RuleFor(x => x.Content)
            .NotEmpty().WithMessage("Question content is required.")
            .Length(3, 1000).WithMessage("Question content must be between 3 and 1000 characters.");

        RuleFor(x => x.Answers)
            .NotNull()
            .Must(a => a is not null && a.Count >= 2)
            .WithMessage("Question must have at least 2 answers.")
            .Must(a => a is null || a.All(item => !string.IsNullOrWhiteSpace(item) && item.Trim().Length <= 1000))
            .WithMessage("Each answer must be non-empty and at most 1000 characters.")
            .Must(a => a is null || a.Select(i => i.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == a.Count)
            .WithMessage("You cannot add duplicated answers for the same question.");
    }
}

internal sealed class CreateQuestionCommandHandler(
    IPollRepository pollRepository,
    IQuestionRepository questionRepository,
    IUnitOfWork unitOfWork,
    HybridCache cache)
    : ICommandHandler<CreateQuestionCommand, QuestionResponse>
{
    public async Task<Result<QuestionResponse>> Handle(CreateQuestionCommand request, CancellationToken cancellationToken)
    {
        if (!await pollRepository.AnyAsync(p => p.Id == request.PollId, cancellationToken))
        {
            return Result.Failure<QuestionResponse>(PollErrors.NotFound);
        }

        var trimmedContent = request.Content.Trim();
        if (await questionRepository.ExistsByContentAsync(request.PollId, trimmedContent, null, cancellationToken))
        {
            return Result.Failure<QuestionResponse>(QuestionErrors.DuplicatedContent);
        }

        var question = new Question
        {
            PollId = request.PollId,
            Content = trimmedContent,
            IsActive = true,
            Answers = request.Answers
                .Select(a => new Answer { Content = a.Trim(), IsActive = true })
                .ToList()
        };

        await questionRepository.AddAsync(question, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveAsync(QuestionCacheKeys.AvailableQuestions(request.PollId), cancellationToken);

        return Result.Success(question.Adapt<QuestionResponse>());
    }
}

public sealed record UpdateQuestionCommand(
    int PollId,
    int QuestionId,
    string Content,
    IReadOnlyList<string> Answers) : ICommand;

public sealed class UpdateQuestionCommandValidator : AbstractValidator<UpdateQuestionCommand>
{
    public UpdateQuestionCommandValidator()
    {
        RuleFor(x => x.PollId).GreaterThan(0);
        RuleFor(x => x.QuestionId).GreaterThan(0);

        RuleFor(x => x.Content)
            .NotEmpty().WithMessage("Question content is required.")
            .Length(3, 1000).WithMessage("Question content must be between 3 and 1000 characters.");

        RuleFor(x => x.Answers)
            .NotNull()
            .Must(a => a is not null && a.Count >= 2)
            .WithMessage("Question must have at least 2 answers.")
            .Must(a => a is null || a.All(item => !string.IsNullOrWhiteSpace(item) && item.Trim().Length <= 1000))
            .WithMessage("Each answer must be non-empty and at most 1000 characters.")
            .Must(a => a is null || a.Select(i => i.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == a.Count)
            .WithMessage("You cannot add duplicated answers for the same question.");
    }
}

internal sealed class UpdateQuestionCommandHandler(
    IQuestionRepository questionRepository,
    IUnitOfWork unitOfWork,
    HybridCache cache)
    : ICommandHandler<UpdateQuestionCommand>
{
    public async Task<Result> Handle(UpdateQuestionCommand request, CancellationToken cancellationToken)
    {
        var question = await questionRepository.GetByIdWithAnswersAsync(
            request.PollId,
            request.QuestionId,
            asTracking: true,
            cancellationToken);

        if (question is null)
        {
            return Result.Failure(QuestionErrors.NotFound);
        }

        var trimmedContent = request.Content.Trim();
        if (await questionRepository.ExistsByContentAsync(request.PollId, trimmedContent, request.QuestionId, cancellationToken))
        {
            return Result.Failure(QuestionErrors.DuplicatedContent);
        }

        question.Content = trimmedContent;

        var incomingAnswers = request.Answers.Select(a => a.Trim()).ToList();

        foreach (var existing in question.Answers)
        {
            existing.IsActive = incomingAnswers.Contains(existing.Content, StringComparer.OrdinalIgnoreCase);
        }

        var existingContents = question.Answers.Select(a => a.Content).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var incoming in incomingAnswers.Where(a => !existingContents.Contains(a)))
        {
            question.Answers.Add(new Answer { Content = incoming, IsActive = true });
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveAsync(QuestionCacheKeys.AvailableQuestions(request.PollId), cancellationToken);

        return Result.Success();
    }
}

public sealed record ToggleQuestionStatusCommand(int PollId, int QuestionId) : ICommand;

internal sealed class ToggleQuestionStatusCommandHandler(
    IQuestionRepository questionRepository,
    IUnitOfWork unitOfWork,
    HybridCache cache)
    : ICommandHandler<ToggleQuestionStatusCommand>
{
    public async Task<Result> Handle(ToggleQuestionStatusCommand request, CancellationToken cancellationToken)
    {
        var question = await questionRepository.GetByIdWithAnswersAsync(
            request.PollId,
            request.QuestionId,
            asTracking: true,
            cancellationToken);

        if (question is null)
        {
            return Result.Failure(QuestionErrors.NotFound);
        }

        question.ToggleStatus();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cache.RemoveAsync(QuestionCacheKeys.AvailableQuestions(request.PollId), cancellationToken);

        return Result.Success();
    }
}
