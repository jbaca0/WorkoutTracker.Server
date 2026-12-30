using WorkoutTracker.Server.DataTransferObjects.Common;

namespace WorkoutTracker.Server.DataTransferObjects.Responses.Feedback;

public class FeedbackListResponse
{
    public List<AdminFeedback> feedback { get; set; } = [];
    public int totalCount { get; set; }
}
