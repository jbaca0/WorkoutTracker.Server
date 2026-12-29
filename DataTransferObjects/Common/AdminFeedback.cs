namespace WorkoutTracker.Server.DataTransferObjects.Common;

/// <summary>
/// Feedback as an admin sees it: the submission plus who sent it and why it was dismissed.
/// </summary>
public class AdminFeedback : Feedback
{
    /// <summary>Null when the account that sent it no longer exists.</summary>
    public string? userEmail { get; set; }
    public string? dismissReason { get; set; }
}
