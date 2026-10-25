using System.Security.Claims;
using WorkoutTracker.Server.DataTransferObjects.Requests.Feedback;
using WorkoutTracker.Server.DataTransferObjects.Responses.Feedback;
using WorkoutTracker.Server.Extensions;
using WorkoutTracker.Server.Models.Repositories;

namespace WorkoutTracker.Server.Handlers;

public static class FeedbackHandler
{
    /// <summary>
    /// Submissions allowed per user within <see cref="RateLimitWindow"/>.
    /// </summary>
    public const int RateLimitCount = 10;
    public static readonly TimeSpan RateLimitWindow = TimeSpan.FromHours(1);

    public static async Task<IResult> SubmitFeedback(
        SubmitFeedbackRequest request,
        ClaimsPrincipal user,
        FeedbackRepository feedbackRepository)
    {
        if (!user.TryGetUserId(out var userId))
        {
            return Results.Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(request.body))
        {
            return Results.BadRequest("Feedback cannot be empty.");
        }

        if (request.body.Trim().Length > Models.Feedback.MaxBodyLength)
        {
            return Results.BadRequest($"Feedback cannot exceed {Models.Feedback.MaxBodyLength} characters.");
        }

        var now = DateTime.UtcNow;

        var recentCount = await feedbackRepository.CountByUserSinceAsync(userId, now - RateLimitWindow);
        if (recentCount >= RateLimitCount)
        {
            return Results.StatusCode(StatusCodes.Status429TooManyRequests);
        }

        var feedback = DomainObjects.Feedback.FromData(request, userId, now);
        var saved = await feedbackRepository.AddAsync(feedback);

        return Results.Ok(new SubmitFeedbackResponse { feedback = saved.ToData() });
    }
}
