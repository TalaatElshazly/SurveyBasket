namespace SurveyBasket.Domain.Entities;

public sealed class Question : AuditableEntity
{
    public int Id { get; set; }
    public string Content { get; set; } = string.Empty;
    public int PollId { get; set; }
    public bool IsActive { get; set; } = true;

    public Poll Poll { get; set; } = default!;
    public ICollection<Answer> Answers { get; set; } = [];
    public ICollection<VoteAnswer> VoteAnswers { get; set; } = [];

    public void ToggleStatus() => IsActive = !IsActive;
}

public sealed class Answer
{
    public int Id { get; set; }
    public string Content { get; set; } = string.Empty;
    public int QuestionId { get; set; }
    public bool IsActive { get; set; } = true;

    public Question Question { get; set; } = default!;
}
