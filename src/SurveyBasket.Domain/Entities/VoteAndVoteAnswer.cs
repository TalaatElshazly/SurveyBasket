namespace SurveyBasket.Domain.Entities;

public sealed class Vote
{
    public int Id { get; set; }
    public int PollId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime SubmittedOn { get; set; } = DateTime.UtcNow;

    public Poll Poll { get; set; } = default!;
    public ICollection<VoteAnswer> VoteAnswers { get; set; } = [];
}

public sealed class VoteAnswer
{
    public int Id { get; set; }
    public int VoteId { get; set; }
    public int QuestionId { get; set; }
    public int AnswerId { get; set; }

    public Vote Vote { get; set; } = default!;
    public Question Question { get; set; } = default!;
    public Answer Answer { get; set; } = default!;
}
