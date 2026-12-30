using FluentAssertions;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using WorkoutTracker.Server.DataTransferObjects.Requests.Feedback;
using WorkoutTracker.Server.DataTransferObjects.Responses.Feedback;
using WorkoutTracker.Server.Enums;
using WorkoutTracker.Server.Handlers;
using WorkoutTracker.Server.Models;
using WorkoutTracker.Server.Models.Repositories;
using WorkoutTracker.Server.Tests.Helpers;
using Xunit;

namespace WorkoutTracker.Server.Tests.Handlers;

public class FeedbackAdminHandlerTests
{
    private static readonly DateTime BaseTime = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly ApplicationDbContext dbContext = DbContextFactory.CreateInMemory();
    private FeedbackRepository Repository => new(dbContext);

    private Models.Feedback Store(
        string body = "Something is broken",
        FeedbackStatus status = FeedbackStatus.New,
        int minutes = 0,
        Guid? userId = null,
        string? dismissReason = null)
    {
        var model = new Models.Feedback
        {
            Id = Guid.NewGuid(),
            UserId = userId ?? Guid.NewGuid(),
            Body = body,
            Type = FeedbackType.Bug,
            Screen = "workout",
            CreatedAt = BaseTime.AddMinutes(minutes),
            Status = status,
            DismissReason = dismissReason
        };
        dbContext.Feedbacks.Add(model);
        dbContext.SaveChanges();
        return model;
    }

    private async Task<FeedbackListResponse> List(FeedbackStatus? status = null, int limit = 50, int offset = 0)
    {
        var result = await FeedbackHandler.GetFeedback(Repository, status, limit, offset);
        return result.Should().BeOfType<Ok<FeedbackListResponse>>().Subject.Value!;
    }

    private Task<Microsoft.AspNetCore.Http.IResult> Dismiss(Guid id, string? reason = null) =>
        FeedbackHandler.DismissFeedback(id, new DismissFeedbackRequest { reason = reason }, Repository);

    [Fact]
    public async Task GetFeedback_ReturnsTheNewestFirst()
    {
        Store("older", minutes: 0);
        Store("newer", minutes: 5);

        var response = await List();

        response.feedback.Select(f => f.body).Should().Equal("newer", "older");
        response.totalCount.Should().Be(2);
    }

    [Fact]
    public async Task GetFeedback_FiltersByStatus()
    {
        Store("open");
        Store("closed", FeedbackStatus.Dismissed, dismissReason: "Duplicate");

        var response = await List(FeedbackStatus.Dismissed);

        var item = response.feedback.Should().ContainSingle().Subject;
        item.body.Should().Be("closed");
        item.dismissReason.Should().Be("Duplicate");
        response.totalCount.Should().Be(1);
    }

    [Fact]
    public async Task GetFeedback_PagesWhileCountingEveryMatch()
    {
        for (var i = 0; i < 5; i++) Store($"item {i}", minutes: i);

        var response = await List(limit: 2, offset: 2);

        response.feedback.Select(f => f.body).Should().Equal("item 2", "item 1");
        response.totalCount.Should().Be(5);
    }

    [Theory]
    [InlineData(-1, -5, 1)]
    [InlineData(10_000, 0, FeedbackHandler.MaxPageSize)]
    public async Task GetFeedback_CapsThePageSize(int limit, int offset, int expected)
    {
        for (var i = 0; i < FeedbackHandler.MaxPageSize + 1; i++) Store(minutes: i);

        var response = await List(limit: limit, offset: offset);

        response.feedback.Should().HaveCount(expected);
    }

    [Fact]
    public async Task GetFeedback_IncludesTheSendersEmailWhenTheAccountStillExists()
    {
        var userId = Guid.NewGuid();
        dbContext.Users.Add(new IdentityUser { Id = userId.ToString(), Email = "lifter@example.com" });
        Store("known", minutes: 1, userId: userId);
        Store("deleted account");

        var response = await List();

        response.feedback.Select(f => f.userEmail).Should().Equal("lifter@example.com", null);
    }

    [Fact]
    public void FromModel_MarksTheCreatedDateAsUtc()
    {
        var model = new Models.Feedback { CreatedAt = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Unspecified) };

        var feedback = WorkoutTracker.Server.DomainObjects.Feedback.FromModel(model);

        feedback.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
        feedback.CreatedAt.Hour.Should().Be(12);
    }

    [Theory]
    [InlineData("  Duplicate  ", "Duplicate")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public async Task DismissFeedback_StoresTheTrimmedReason(string? reason, string? stored)
    {
        var feedback = Store();

        var result = await Dismiss(feedback.Id, reason);

        result.Should().BeOfType<NoContent>();
        feedback.Status.Should().Be(FeedbackStatus.Dismissed);
        feedback.DismissReason.Should().Be(stored);
    }

    [Fact]
    public async Task DismissFeedback_WithAReasonOverTheLimit_ReturnsBadRequest()
    {
        var feedback = Store();

        var result = await Dismiss(feedback.Id, new string('a', Models.Feedback.MaxDismissReasonLength + 1));

        result.Should().BeOfType<BadRequest<string>>();
        feedback.Status.Should().Be(FeedbackStatus.New);
    }

    [Theory]
    [InlineData(FeedbackStatus.Clustered)]
    [InlineData(FeedbackStatus.Linked)]
    [InlineData(FeedbackStatus.Dismissed)]
    public async Task DismissFeedback_ThatIsNotNew_ReturnsConflictAndChangesNothing(FeedbackStatus status)
    {
        var feedback = Store(status: status, dismissReason: "original");

        var result = await Dismiss(feedback.Id, "replacement");

        result.Should().BeOfType<Conflict<string>>();
        feedback.Status.Should().Be(status);
        feedback.DismissReason.Should().Be("original");
    }

    [Fact]
    public async Task RestoreFeedback_ReturnsItToNewAndClearsTheReason()
    {
        var feedback = Store(status: FeedbackStatus.Dismissed, dismissReason: "Mistake");

        var result = await FeedbackHandler.RestoreFeedback(feedback.Id, Repository);

        result.Should().BeOfType<NoContent>();
        feedback.Status.Should().Be(FeedbackStatus.New);
        feedback.DismissReason.Should().BeNull();
    }

    [Fact]
    public async Task RestoreFeedback_ThatIsNotDismissed_ReturnsConflict()
    {
        var feedback = Store(status: FeedbackStatus.Linked);

        var result = await FeedbackHandler.RestoreFeedback(feedback.Id, Repository);

        result.Should().BeOfType<Conflict<string>>();
        feedback.Status.Should().Be(FeedbackStatus.Linked);
    }

    [Fact]
    public async Task DismissAndRestore_WithAnUnknownId_ReturnNotFound()
    {
        (await Dismiss(Guid.NewGuid())).Should().BeOfType<NotFound>();
        (await FeedbackHandler.RestoreFeedback(Guid.NewGuid(), Repository)).Should().BeOfType<NotFound>();
    }
}
