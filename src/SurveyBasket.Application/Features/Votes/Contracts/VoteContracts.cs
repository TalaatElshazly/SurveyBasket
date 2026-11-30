namespace SurveyBasket.Application.Features.Votes.Contracts;

public sealed record VoteAnswerRequest(
    int QuestionId,
    int AnswerId);

public sealed record VoteRequest(
    IReadOnlyList<VoteAnswerRequest> Answers);
