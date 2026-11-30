using System.Linq.Expressions;
using SurveyBasket.Domain.Entities;

namespace SurveyBasket.Domain.Repositories;

public interface IRepository<TEntity> where TEntity : class
{
    Task<TEntity?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TEntity>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<bool> AnyAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken = default);
    Task AddAsync(TEntity entity, CancellationToken cancellationToken = default);
    void Update(TEntity entity);
    void Remove(TEntity entity);
}

public interface IPollRepository : IRepository<Poll>
{
    Task<IReadOnlyList<Poll>> GetAllReadOnlyAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Poll>> GetCurrentActiveAsync(DateOnly today, CancellationToken cancellationToken = default);
    Task<bool> ExistsByTitleAsync(string title, int? excludeId = null, CancellationToken cancellationToken = default);
    Task<bool> DeleteByIdAsync(int id, CancellationToken cancellationToken = default);
}

public interface IQuestionRepository : IRepository<Question>
{
    Task<IReadOnlyList<Question>> GetByPollIdReadOnlyAsync(int pollId, string? searchTerm = null, CancellationToken cancellationToken = default);
    Task<Question?> GetByIdWithAnswersAsync(int pollId, int questionId, bool asTracking = false, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Question>> GetActiveByPollIdReadOnlyAsync(int pollId, CancellationToken cancellationToken = default);
    Task<bool> ExistsByContentAsync(int pollId, string content, int? excludeQuestionId = null, CancellationToken cancellationToken = default);
}

public sealed record VoterAnswerSummary(string Question, string Answer);
public sealed record SingleVoteSummary(string VoterName, DateTime VoteDate, IReadOnlyList<VoterAnswerSummary> SelectedAnswers);
public sealed record PollVotesSummary(string Title, IReadOnlyList<SingleVoteSummary> Votes);
public sealed record VotesPerDaySummary(DateOnly Date, int NumberOfVotes);
public sealed record VotesPerAnswerSummary(string Answer, int Count);
public sealed record VotesPerQuestionSummary(string Question, IReadOnlyList<VotesPerAnswerSummary> SelectedAnswers);

public interface IVoteRepository : IRepository<Vote>
{
    Task<bool> HasUserVotedAsync(int pollId, string userId, CancellationToken cancellationToken = default);
    Task<PollVotesSummary?> GetPollVotesAsync(int pollId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VotesPerDaySummary>> GetVotesPerDayAsync(int pollId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VotesPerQuestionSummary>> GetVotesPerQuestionAsync(int pollId, CancellationToken cancellationToken = default);
}

public interface ISecurityAuditRepository
{
    Task AddAsync(SecurityAuditLog auditLog, CancellationToken cancellationToken = default);
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
