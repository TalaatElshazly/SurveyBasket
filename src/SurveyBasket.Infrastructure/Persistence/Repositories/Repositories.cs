using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SurveyBasket.Domain.Entities;
using SurveyBasket.Domain.Repositories;

namespace SurveyBasket.Infrastructure.Persistence.Repositories;

internal class Repository<TEntity>(ApplicationDbContext dbContext) : IRepository<TEntity>
    where TEntity : class
{
    protected readonly ApplicationDbContext DbContext = dbContext;
    protected readonly DbSet<TEntity> DbSet = dbContext.Set<TEntity>();

    public virtual async Task<TEntity?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        await DbSet.FindAsync([id], cancellationToken);

    public virtual async Task<IReadOnlyList<TEntity>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().ToListAsync(cancellationToken);

    public virtual async Task<bool> AnyAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken = default) =>
        await DbSet.AnyAsync(predicate, cancellationToken);

    public virtual async Task AddAsync(TEntity entity, CancellationToken cancellationToken = default) =>
        await DbSet.AddAsync(entity, cancellationToken);

    public virtual void Update(TEntity entity) => DbSet.Update(entity);

    public virtual void Remove(TEntity entity) => DbSet.Remove(entity);
}

internal sealed class PollRepository(ApplicationDbContext dbContext)
    : Repository<Poll>(dbContext), IPollRepository
{
    public async Task<IReadOnlyList<Poll>> GetAllReadOnlyAsync(CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .OrderByDescending(p => p.StartsAt)
            .ThenBy(p => p.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Poll>> GetCurrentActiveAsync(DateOnly today, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Where(p => p.IsPublished && p.StartsAt <= today && p.EndsAt >= today)
            .OrderBy(p => p.EndsAt)
            .ToListAsync(cancellationToken);

    public async Task<bool> ExistsByTitleAsync(string title, int? excludeId = null, CancellationToken cancellationToken = default) =>
        await DbSet.AnyAsync(
            p => p.Title == title && (!excludeId.HasValue || p.Id != excludeId.Value),
            cancellationToken);

    public async Task<bool> DeleteByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var deletedRows = await DbSet
            .Where(p => p.Id == id)
            .ExecuteDeleteAsync(cancellationToken);

        return deletedRows > 0;
    }
}

internal sealed class QuestionRepository(ApplicationDbContext dbContext)
    : Repository<Question>(dbContext), IQuestionRepository
{
    public async Task<IReadOnlyList<Question>> GetByPollIdReadOnlyAsync(
        int pollId,
        string? searchTerm = null,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet
            .AsNoTracking()
            .Where(q => q.PollId == pollId);

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            query = query.Where(q => q.Content.Contains(term));
        }

        return await query
            .Include(q => q.Answers.Where(a => a.IsActive))
            .OrderBy(q => q.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<Question?> GetByIdWithAnswersAsync(
        int pollId,
        int questionId,
        bool asTracking = false,
        CancellationToken cancellationToken = default)
    {
        var query = asTracking ? DbSet.AsQueryable() : DbSet.AsNoTracking();

        return await query
            .Include(q => q.Answers)
            .SingleOrDefaultAsync(q => q.PollId == pollId && q.Id == questionId, cancellationToken);
    }

    public async Task<IReadOnlyList<Question>> GetActiveByPollIdReadOnlyAsync(
        int pollId,
        CancellationToken cancellationToken = default) =>
        await DbSet
            .AsNoTracking()
            .Where(q => q.PollId == pollId && q.IsActive)
            .Include(q => q.Answers.Where(a => a.IsActive))
            .OrderBy(q => q.Id)
            .ToListAsync(cancellationToken);

    public async Task<bool> ExistsByContentAsync(
        int pollId,
        string content,
        int? excludeQuestionId = null,
        CancellationToken cancellationToken = default) =>
        await DbSet.AnyAsync(
            q => q.PollId == pollId
                 && q.Content == content
                 && (!excludeQuestionId.HasValue || q.Id != excludeQuestionId.Value),
            cancellationToken);
}

internal sealed class VoteRepository(ApplicationDbContext dbContext)
    : Repository<Vote>(dbContext), IVoteRepository
{
    public async Task<bool> HasUserVotedAsync(int pollId, string userId, CancellationToken cancellationToken = default) =>
        await DbSet.AnyAsync(v => v.PollId == pollId && v.UserId == userId, cancellationToken);

    public async Task<PollVotesSummary?> GetPollVotesAsync(int pollId, CancellationToken cancellationToken = default)
    {
        var poll = await DbContext.Polls
            .AsNoTracking()
            .Where(p => p.Id == pollId)
            .Select(p => new { p.Id, p.Title })
            .SingleOrDefaultAsync(cancellationToken);

        if (poll is null)
        {
            return null;
        }

        var votes = await (
            from vote in DbContext.Votes.AsNoTracking()
            join user in DbContext.Users.AsNoTracking() on vote.UserId equals user.Id
            where vote.PollId == pollId
            orderby vote.SubmittedOn descending
            select new SingleVoteSummary(
                user.FirstName + " " + user.LastName,
                vote.SubmittedOn,
                vote.VoteAnswers
                    .Select(va => new VoterAnswerSummary(va.Question.Content, va.Answer.Content))
                    .ToList()))
            .ToListAsync(cancellationToken);

        return new PollVotesSummary(poll.Title, votes);
    }

    public async Task<IReadOnlyList<VotesPerDaySummary>> GetVotesPerDayAsync(
        int pollId,
        CancellationToken cancellationToken = default) =>
        await DbSet
            .AsNoTracking()
            .Where(v => v.PollId == pollId)
            .GroupBy(v => DateOnly.FromDateTime(v.SubmittedOn))
            .Select(g => new VotesPerDaySummary(g.Key, g.Count()))
            .OrderBy(x => x.Date)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<VotesPerQuestionSummary>> GetVotesPerQuestionAsync(
        int pollId,
        CancellationToken cancellationToken = default) =>
        await DbContext.VoteAnswers
            .AsNoTracking()
            .Where(va => va.Vote.PollId == pollId)
            .Select(va => new
            {
                QuestionContent = va.Question.Content,
                AnswerContent = va.Answer.Content
            })
            .GroupBy(x => x.QuestionContent)
            .Select(qg => new VotesPerQuestionSummary(
                qg.Key,
                qg.GroupBy(a => a.AnswerContent)
                    .Select(ag => new VotesPerAnswerSummary(ag.Key, ag.Count()))
                    .ToList()))
            .ToListAsync(cancellationToken);
}

internal sealed class SecurityAuditRepository(ApplicationDbContext dbContext) : ISecurityAuditRepository
{
    public async Task AddAsync(SecurityAuditLog auditLog, CancellationToken cancellationToken = default)
    {
        await dbContext.SecurityAuditLogs.AddAsync(auditLog, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class UnitOfWork(ApplicationDbContext dbContext) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
