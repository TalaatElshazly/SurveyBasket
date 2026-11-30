using SurveyBasket.Application.Abstractions.Messaging;
using SurveyBasket.Domain.Abstractions;
using SurveyBasket.Domain.Errors;
using SurveyBasket.Domain.Repositories;

namespace SurveyBasket.Application.Features.Results;

public sealed record QuestionAnswerResponse(string Question, string Answer);

public sealed record VoteResponse(
    string VoterName,
    DateTime VoteDate,
    IReadOnlyList<QuestionAnswerResponse> SelectedAnswers);

public sealed record PollVotesResponse(
    string Title,
    IReadOnlyList<VoteResponse> Votes);

public sealed record VotesPerDayResponse(
    DateOnly Date,
    int NumberOfVotes);

public sealed record VotesPerAnswerResponse(
    string Answer,
    int Count,
    double Percentage);

public sealed record VotesPerQuestionResponse(
    string Question,
    IReadOnlyList<VotesPerAnswerResponse> SelectedAnswers);

public sealed record GetPollVotesQuery(int PollId) : IQuery<PollVotesResponse>;

internal sealed class GetPollVotesQueryHandler(IVoteRepository voteRepository)
    : IQueryHandler<GetPollVotesQuery, PollVotesResponse>
{
    public async Task<Result<PollVotesResponse>> Handle(GetPollVotesQuery request, CancellationToken cancellationToken)
    {
        var summary = await voteRepository.GetPollVotesAsync(request.PollId, cancellationToken);
        if (summary is null)
        {
            return Result.Failure<PollVotesResponse>(PollErrors.NotFound);
        }

        var response = new PollVotesResponse(
            summary.Title,
            summary.Votes
                .Select(v => new VoteResponse(
                    v.VoterName,
                    v.VoteDate,
                    v.SelectedAnswers.Select(sa => new QuestionAnswerResponse(sa.Question, sa.Answer)).ToList()))
                .ToList());

        return Result.Success(response);
    }
}

public sealed record GetVotesPerDayQuery(int PollId) : IQuery<IReadOnlyList<VotesPerDayResponse>>;

internal sealed class GetVotesPerDayQueryHandler(
    IPollRepository pollRepository,
    IVoteRepository voteRepository)
    : IQueryHandler<GetVotesPerDayQuery, IReadOnlyList<VotesPerDayResponse>>
{
    public async Task<Result<IReadOnlyList<VotesPerDayResponse>>> Handle(
        GetVotesPerDayQuery request,
        CancellationToken cancellationToken)
    {
        if (!await pollRepository.AnyAsync(p => p.Id == request.PollId, cancellationToken))
        {
            return Result.Failure<IReadOnlyList<VotesPerDayResponse>>(PollErrors.NotFound);
        }

        var daily = await voteRepository.GetVotesPerDayAsync(request.PollId, cancellationToken);
        var response = daily
            .Select(d => new VotesPerDayResponse(d.Date, d.NumberOfVotes))
            .ToList();

        return Result.Success<IReadOnlyList<VotesPerDayResponse>>(response);
    }
}

public sealed record GetVotesPerQuestionQuery(int PollId) : IQuery<IReadOnlyList<VotesPerQuestionResponse>>;

internal sealed class GetVotesPerQuestionQueryHandler(
    IPollRepository pollRepository,
    IVoteRepository voteRepository)
    : IQueryHandler<GetVotesPerQuestionQuery, IReadOnlyList<VotesPerQuestionResponse>>
{
    public async Task<Result<IReadOnlyList<VotesPerQuestionResponse>>> Handle(
        GetVotesPerQuestionQuery request,
        CancellationToken cancellationToken)
    {
        if (!await pollRepository.AnyAsync(p => p.Id == request.PollId, cancellationToken))
        {
            return Result.Failure<IReadOnlyList<VotesPerQuestionResponse>>(PollErrors.NotFound);
        }

        var items = await voteRepository.GetVotesPerQuestionAsync(request.PollId, cancellationToken);

        var response = items.Select(q =>
        {
            var total = q.SelectedAnswers.Sum(a => a.Count);
            var answers = q.SelectedAnswers
                .Select(a => new VotesPerAnswerResponse(
                    a.Answer,
                    a.Count,
                    total > 0 ? Math.Round((double)a.Count / total * 100, 2) : 0))
                .ToList();

            return new VotesPerQuestionResponse(q.Question, answers);
        }).ToList();

        return Result.Success<IReadOnlyList<VotesPerQuestionResponse>>(response);
    }
}
