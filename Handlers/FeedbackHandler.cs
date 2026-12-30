using System.Security.Claims;
using WorkoutTracker.Server.DataTransferObjects.Requests.Feedback;
using WorkoutTracker.Server.DataTransferObjects.Responses.Feedback;
using WorkoutTracker.Server.Enums;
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

    public const int MaxPageSize = 200;

    public static async Task<IResult> GetFeedback(
        FeedbackRepository feedbackRepository,
        FeedbackStatus? status = null,
        int limit = 50,
        int offset = 0)
    {
        var (feedback, totalCount) = await feedbackRepository.GetPageAsync(
            status, Math.Clamp(limit, 1, MaxPageSize), Math.Max(offset, 0));
        var emails = await feedbackRepository.GetUserEmailsAsync(feedback.Select(f => f.UserId));

        return Results.Ok(new FeedbackListResponse
        {
            feedback = feedback.Select(f => f.ToAdminData(emails.GetValueOrDefault(f.UserId))).ToList(),
            totalCount = totalCount
        });
    }

    public static async Task<IResult> DismissFeedback(
        Guid id,
        DismissFeedbackRequest request,
        FeedbackRepository feedbackRepository)
    {
        var reason = string.IsNullOrWhiteSpace(request.reason) ? null : request.reason.Trim();
        if (reason?.Length > Models.Feedback.MaxDismissReasonLength)
        {
            return Results.BadRequest(
                $"The reason cannot exceed {Models.Feedback.MaxDismissReasonLength} characters.");
        }

        return await ChangeStatus(
            id, FeedbackStatus.New, FeedbackStatus.Dismissed, reason,
            "Only new feedback can be dismissed.", feedbackRepository);
    }

    public static async Task<IResult> RestoreFeedback(
        Guid id,
        FeedbackRepository feedbackRepository)
    {
        return await ChangeStatus(
            id, FeedbackStatus.Dismissed, FeedbackStatus.New, null,
            "Only dismissed feedback can be restored.", feedbackRepository);
    }

    private static async Task<IResult> ChangeStatus(
        Guid id,
        FeedbackStatus from,
        FeedbackStatus to,
        string? dismissReason,
        string conflictMessage,
        FeedbackRepository feedbackRepository)
    {
        var feedback = await feedbackRepository.GetByIdAsync(id);
        if (feedback == null)
        {
            return Results.NotFound();
        }

        if (feedback.Status != from)
        {
            return Results.Conflict(conflictMessage);
        }

        await feedbackRepository.SetStatusAsync(id, to, dismissReason);
        return Results.NoContent();
    }
}
