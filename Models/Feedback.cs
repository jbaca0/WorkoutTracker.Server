using System;
using WorkoutTracker.Server.Enums;

namespace WorkoutTracker.Server.Models;

public class Feedback
{
    public const int MaxBodyLength = 2000;
    public const int MaxContextFieldLength = 128;
    public const int MaxContextJsonLength = 4000;
    public const int MaxDismissReasonLength = 500;

    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Body { get; set; } = string.Empty;
    public FeedbackType Type { get; set; }
    public string? Screen { get; set; }
    public string? AppVersion { get; set; }
    public string? Platform { get; set; }
    public string? OsVersion { get; set; }
    public string? ContextJson { get; set; }
    public DateTime CreatedAt { get; set; }
    public FeedbackStatus Status { get; set; }
    public string? DismissReason { get; set; }
}
