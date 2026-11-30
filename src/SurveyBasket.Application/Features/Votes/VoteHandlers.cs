using FluentValidation;
using Mapster;
using Microsoft.Extensions.Caching.Hybrid;
using SurveyBasket.Application.Abstractions.Messaging;
using SurveyBasket.Application.Features.Questions;
using SurveyBasket.Application.Features.Questions.Contracts;
using SurveyBasket.Application.Features.Votes.Contracts;
using SurveyBasket.Domain.Abstractions;
using SurveyBasket.Domain.Entities;
using SurveyBasket.Domain.Errors;
using SurveyBasket.Domain.Repositories;

namespace SurveyBasket.Application.Features.Votes;

public sealed record GetAvailableQuestionsForVotingQuery(int PollId, string UserId)
    : IQuery<IReadOnlyList<QuestionResponse>>;

internal sealed class GetAvailableQuestionsForVotingQueryHandler(
    IPollRepository pollRepository,
    IQuestionRepository questionRepository,
    IVoteRepository voteRepository,
    HybridCache cache)
    : IQueryHandler<GetAvailableQuestionsForVotingQuery, IReadOnlyList<QuestionResponse>>
{
    public async Task<Result<IReadOnlyList<QuestionResponse>>> Handle(
        GetAvailableQuestionsForVotingQuery request,
        CancellationToken cancellationToken)
    {
        if (await voteRepository.HasUserVotedAsync(request.PollId, request.UserId, cancellationToken))
        {
            return Result.Failure<IReadOnlyList<QuestionResponse>>(VoteErrors.DuplicatedVote);
        }

        var poll = await pollRepository.GetByIdAsync(request.PollId, cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (poll is null || !poll.IsCurrentlyActive(today))
        {
            return Result.Failure<IReadOnlyList<QuestionResponse>>(PollErrors.NotAvailableForVoting);
        }

        var questions = await cache.GetOrCreateAsync(
            QuestionCacheKeys.AvailableQuestions(request.PollId),
            async ct =>
            {
                var activeQuestions = await questionRepository.GetActiveByPollIdReadOnlyAsync(request.PollId, ct);
                return activeQuestions.Adapt<IReadOnlyList<QuestionResponse>>();
            },
            cancellationToken: cancellationToken);

        return Result.Success(questions);
    }
}

public sealed record SubmitVoteCommand(
    int PollId,
    string UserId,
    IReadOnlyList<VoteAnswerRequest> Answers) : ICommand;

public sealed class SubmitVoteCommandValidator : AbstractValidator<SubmitVoteCommand>
{
    public SubmitVoteCommandValidator()
    {
        RuleFor(x => x.PollId).GreaterThan(0);
        RuleFor(x => x.UserId).NotEmpty();

        RuleFor(x => x.Answers)
            .NotEmpty().WithMessage("At least one answer must be submitted.")
            .Must(a => a is null || a.Select(v => v.QuestionId).Distinct().Count() == a.Count)
            .WithMessage("Each question can only be answered once per vote.");

        RuleForEach(x => x.Answers).ChildRules(answer =>
        {
            answer.RuleFor(a => a.QuestionId).GreaterThan(0);
            answer.RuleFor(a => a.AnswerId).GreaterThan(0);
        });
    }
}

internal sealed class SubmitVoteCommandHandler(
    IPollRepository pollRepository,
    IQuestionRepository questionRepository,
    IVoteRepository voteRepository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<SubmitVoteCommand>
{
    public async Task<Result> Handle(SubmitVoteCommand request, CancellationToken cancellationToken)
    {
        if (await voteRepository.HasUserVotedAsync(request.PollId, request.UserId, cancellationToken))
        {
            return Result.Failure(VoteErrors.DuplicatedVote);
        }

        var poll = await pollRepository.GetByIdAsync(request.PollId, cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (poll is null || !poll.IsCurrentlyActive(today))
        {
            return Result.Failure(PollErrors.NotAvailableForVoting);
        }

        var activeQuestions = await questionRepository.GetActiveByPollIdReadOnlyAsync(request.PollId, cancellationToken);
        if (activeQuestions.Count == 0)
        {
            return Result.Failure(VoteErrors.InvalidQuestions);
        }

        var activeQuestionMap = activeQuestions.ToDictionary(
            q => q.Id,
            q => q.Answers.Where(a => a.IsActive).Select(a => a.Id).ToHashSet());

        var submittedQuestionIds = request.Answers.Select(a => a.QuestionId).ToHashSet();
        if (!submittedQuestionIds.SetEquals(activeQuestionMap.Keys))
        {
            return Result.Failure(VoteErrors.InvalidQuestions);
        }

        foreach (var submitted in request.Answers)
        {
            if (!activeQuestionMap.TryGetValue(submitted.QuestionId, out var allowedAnswers) ||
                !allowedAnswers.Contains(submitted.AnswerId))
            {
                return Result.Failure(VoteErrors.InvalidQuestions);
            }
        }

        var vote = new Vote
        {
            PollId = request.PollId,
            UserId = request.UserId,
            SubmittedOn = DateTime.UtcNow,
            VoteAnswers = request.Answers
                .Select(a => new VoteAnswer
                {
                    QuestionId = a.QuestionId,
                    AnswerId = a.AnswerId
                })
                .ToList()
        };

        await voteRepository.AddAsync(vote, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
