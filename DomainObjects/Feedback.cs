using System;
using WorkoutTracker.Server.Enums;

namespace WorkoutTracker.Server.DomainObjects;

public class Feedback
{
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

    public static Feedback FromModel(Models.Feedback model)
    {
        return new Feedback
        {
            Id = model.Id,
            UserId = model.UserId,
            Body = model.Body,
            Type = model.Type,
            Screen = model.Screen,
            AppVersion = model.AppVersion,
            Platform = model.Platform,
            OsVersion = model.OsVersion,
            ContextJson = model.ContextJson,
            // SQLite drops the kind. Without it the API sends no "Z" and browsers read UTC as local time.
            CreatedAt = DateTime.SpecifyKind(model.CreatedAt, DateTimeKind.Utc),
            Status = model.Status,
            DismissReason = model.DismissReason
        };
    }

    public Models.Feedback ToModel()
    {
        return new Models.Feedback
        {
            Id = Id,
            UserId = UserId,
            Body = Body,
            Type = Type,
            Screen = Screen,
            AppVersion = AppVersion,
            Platform = Platform,
            OsVersion = OsVersion,
            ContextJson = ContextJson,
            CreatedAt = CreatedAt,
            Status = Status,
            DismissReason = DismissReason
        };
    }

    public static Feedback FromData(
        DataTransferObjects.Requests.Feedback.SubmitFeedbackRequest request,
        Guid userId,
        DateTime createdAt)
    {
        return new Feedback
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Body = request.body?.Trim() ?? string.Empty,
            Type = request.type,
            Screen = Truncate(request.screen, Models.Feedback.MaxContextFieldLength),
            AppVersion = Truncate(request.appVersion, Models.Feedback.MaxContextFieldLength),
            Platform = Truncate(request.platform, Models.Feedback.MaxContextFieldLength),
            OsVersion = Truncate(request.osVersion, Models.Feedback.MaxContextFieldLength),
            ContextJson = Truncate(request.contextJson, Models.Feedback.MaxContextJsonLength),
            CreatedAt = createdAt,
            Status = FeedbackStatus.New
        };
    }

    public DataTransferObjects.Common.Feedback ToData()
    {
        return new DataTransferObjects.Common.Feedback
        {
            id = Id,
            body = Body,
            type = Type,
            screen = Screen,
            appVersion = AppVersion,
            platform = Platform,
            osVersion = OsVersion,
            createdAt = CreatedAt,
            status = Status
        };
    }

    public DataTransferObjects.Common.AdminFeedback ToAdminData(string? userEmail)
    {
        return new DataTransferObjects.Common.AdminFeedback
        {
            id = Id,
            body = Body,
            type = Type,
            screen = Screen,
            appVersion = AppVersion,
            platform = Platform,
            osVersion = OsVersion,
            createdAt = CreatedAt,
            status = Status,
            userEmail = userEmail,
            dismissReason = DismissReason
        };
    }

    /// <summary>
    /// Context fields arrive from the client, so they are capped rather than trusted.
    /// Returns null for null or whitespace-only input.
    /// </summary>
    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed.Substring(0, maxLength);
    }
}
