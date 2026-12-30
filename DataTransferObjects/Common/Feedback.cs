using System;
using WorkoutTracker.Server.Enums;

namespace WorkoutTracker.Server.DataTransferObjects.Common;

public class Feedback
{
    public Guid id { get; set; }
    public string body { get; set; } = string.Empty;
    public FeedbackType type { get; set; }
    public string? screen { get; set; }
    public string? appVersion { get; set; }
    public string? platform { get; set; }
    public string? osVersion { get; set; }
    public DateTime createdAt { get; set; }
    public FeedbackStatus status { get; set; }
}
