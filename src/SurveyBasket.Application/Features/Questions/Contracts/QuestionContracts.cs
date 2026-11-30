namespace SurveyBasket.Application.Features.Questions.Contracts;

public sealed record QuestionRequest(
    string Content,
    IReadOnlyList<string> Answers);

public sealed record AnswerResponse(
    int Id,
    string Content);

public sealed record QuestionResponse(
    int Id,
    string Content,
    bool IsActive,
    IReadOnlyList<AnswerResponse> Answers);
