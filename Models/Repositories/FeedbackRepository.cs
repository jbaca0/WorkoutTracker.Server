using Microsoft.EntityFrameworkCore;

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
    /// Used to rate limit submissions; the endpoint accepts free text from any
    /// authenticated user.
    /// </summary>
    public async Task<int> CountByUserSinceAsync(Guid userId, DateTime since)
    {
        return await dbContext.Feedbacks
            .CountAsync(f => f.UserId == userId && f.CreatedAt >= since);
    }
}
