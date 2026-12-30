using WorkoutTracker.Server.Handlers;

namespace WorkoutTracker.Server.Routes;

public static class FeedbackRoutes
{
    public static void MapFeedbackRoutes(this WebApplication app)
    {
        app.MapPost("/feedback", FeedbackHandler.SubmitFeedback)
            .RequireAuthorization();
    }
}
