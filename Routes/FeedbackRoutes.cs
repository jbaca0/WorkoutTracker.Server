using WorkoutTracker.Server.Handlers;

namespace WorkoutTracker.Server.Routes;

public static class FeedbackRoutes
{
    public static void MapFeedbackRoutes(this WebApplication app)
    {
        app.MapPost("/feedback", FeedbackHandler.SubmitFeedback)
            .RequireAuthorization();

        var admin = app.MapGroup("/admin/feedback")
            .RequireAuthorization("AdminOnly");

        admin.MapGet("", FeedbackHandler.GetFeedback)
            .WithOpenApi();

        admin.MapPost("/{id:guid}/dismiss", FeedbackHandler.DismissFeedback)
            .WithOpenApi();

        admin.MapPost("/{id:guid}/restore", FeedbackHandler.RestoreFeedback)
            .WithOpenApi();
    }
}
