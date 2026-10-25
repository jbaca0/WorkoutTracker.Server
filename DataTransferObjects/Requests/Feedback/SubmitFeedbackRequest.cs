using WorkoutTracker.Server.Enums;

namespace WorkoutTracker.Server.DataTransferObjects.Requests.Feedback;

public class SubmitFeedbackRequest
{
    public string body { get; set; } = string.Empty;
    public FeedbackType type { get; set; }
    public string? screen { get; set; }
    public string? appVersion { get; set; }
    public string? platform { get; set; }
    public string? osVersion { get; set; }
    public string? contextJson { get; set; }
}
