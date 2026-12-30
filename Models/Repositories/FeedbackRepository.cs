using Microsoft.EntityFrameworkCore;
using WorkoutTracker.Server.Enums;

namespace WorkoutTracker.Server.Models.Repositories;

public class FeedbackRepository
{
    private readonly ApplicationDbContext dbContext;

    public FeedbackRepository(ApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<DomainObjects.Feedback> AddAsync(DomainObjects.Feedback feedback)
    {
        var model = feedback.ToModel();
        dbContext.Feedbacks.Add(model);
        await dbContext.SaveChangesAsync();

        return DomainObjects.Feedback.FromModel(model);
    }

    public async Task<DomainObjects.Feedback?> GetByIdAsync(Guid id)
    {
        var model = await dbContext.Feedbacks.FirstOrDefaultAsync(f => f.Id == id);

        return model != null ? DomainObjects.Feedback.FromModel(model) : null;
    }

    /// <summary>
    /// Newest first. TotalCount is every match, not just the returned page.
    /// </summary>
    public async Task<(List<DomainObjects.Feedback> Feedback, int TotalCount)> GetPageAsync(
        FeedbackStatus? status, int limit, int offset)
    {
        var query = dbContext.Feedbacks.AsNoTracking();
        if (status.HasValue)
        {
            query = query.Where(f => f.Status == status.Value);
        }

        var totalCount = await query.CountAsync();
        var models = await query
            .OrderByDescending(f => f.CreatedAt)
            .ThenBy(f => f.Id)
            .Skip(offset)
            .Take(limit)
            .ToListAsync();

        return (models.Select(DomainObjects.Feedback.FromModel).ToList(), totalCount);
    }

    /// <summary>
    /// Emails by user id. Feedback outlives the account that sent it, so ids can be missing.
    /// </summary>
    public async Task<Dictionary<Guid, string?>> GetUserEmailsAsync(IEnumerable<Guid> userIds)
    {
        var ids = userIds.Distinct().Select(id => id.ToString()).ToList();
        var users = await dbContext.Users
            .Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.Email })
            .ToListAsync();

        return users.ToDictionary(u => Guid.Parse(u.Id), u => u.Email);
    }

    public async Task<DomainObjects.Feedback?> SetStatusAsync(
        Guid id, FeedbackStatus status, string? dismissReason)
    {
        var model = await dbContext.Feedbacks.FirstOrDefaultAsync(f => f.Id == id);
        if (model == null) return null;

        model.Status = status;
        model.DismissReason = dismissReason;
        await dbContext.SaveChangesAsync();

        return DomainObjects.Feedback.FromModel(model);
    }

    /// <summary>
    /// Used to rate limit submissions; the endpoint accepts free text from any
    /// authenticated user.
    /// </summary>
    public async Task<int> CountByUserSinceAsync(Guid userId, DateTime since)
    {
        return await dbContext.Feedbacks
            .CountAsync(f => f.UserId == userId && f.CreatedAt >= since);
    }
}
