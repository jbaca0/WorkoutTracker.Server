using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using WorkoutTracker.Server.DataTransferObjects.Requests.Feedback;
using WorkoutTracker.Server.DataTransferObjects.Responses.Feedback;
using WorkoutTracker.Server.Enums;
using WorkoutTracker.Server.Handlers;
using WorkoutTracker.Server.Models.Repositories;
using WorkoutTracker.Server.Tests.Helpers;
using Xunit;

namespace WorkoutTracker.Server.Tests.Handlers;

public class FeedbackHandlerTests
{
    private static SubmitFeedbackRequest MakeRequest(string body = "The target column disappears") =>
        new()
        {
            body = body,
            type = FeedbackType.Bug,
            screen = "/workout/123",
            appVersion = "1.0.0",
            platform = "ios",
            osVersion = "18.2",
            contextJson = "{\"activeWorkoutId\":\"abc\"}"
        };

    private static Models.Feedback MakeStoredFeedback(Guid userId, DateTime createdAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Body = "Earlier feedback",
            Type = FeedbackType.Bug,
            CreatedAt = createdAt,
            Status = FeedbackStatus.New
        };

    [Fact]
    public async Task SubmitFeedback_PersistsTheFeedbackWithItsContext()
    {
        var dbContext = DbContextFactory.CreateInMemory();
        var userId = Guid.NewGuid();

        var result = await FeedbackHandler.SubmitFeedback(
            MakeRequest(),
            ClaimsPrincipalBuilder.WithUserId(userId),
            new FeedbackRepository(dbContext));

        result.Should().BeOfType<Ok<SubmitFeedbackResponse>>();

        var stored = dbContext.Feedbacks.Should().ContainSingle().Subject;
        stored.UserId.Should().Be(userId);
        stored.Body.Should().Be("The target column disappears");
        stored.Type.Should().Be(FeedbackType.Bug);
        stored.Screen.Should().Be("/workout/123");
        stored.AppVersion.Should().Be("1.0.0");
        stored.Platform.Should().Be("ios");
        stored.OsVersion.Should().Be("18.2");
        stored.ContextJson.Should().Be("{\"activeWorkoutId\":\"abc\"}");
    }

    [Fact]
    public async Task SubmitFeedback_StartsTheFeedbackInTheNewStatus()
    {
        var dbContext = DbContextFactory.CreateInMemory();

        var result = await FeedbackHandler.SubmitFeedback(
            MakeRequest(),
            ClaimsPrincipalBuilder.WithUserId(Guid.NewGuid()),
            new FeedbackRepository(dbContext));

        var ok = result.Should().BeOfType<Ok<SubmitFeedbackResponse>>().Subject;
        ok.Value!.feedback.status.Should().Be(FeedbackStatus.New);
        dbContext.Feedbacks.Single().Status.Should().Be(FeedbackStatus.New);
    }

    [Fact]
    public async Task SubmitFeedback_DoesNotEchoTheContextJsonBackToTheClient()
    {
        var dbContext = DbContextFactory.CreateInMemory();

        var result = await FeedbackHandler.SubmitFeedback(
            MakeRequest(),
            ClaimsPrincipalBuilder.WithUserId(Guid.NewGuid()),
            new FeedbackRepository(dbContext));

        var ok = result.Should().BeOfType<Ok<SubmitFeedbackResponse>>().Subject;
        ok.Value!.feedback.body.Should().Be("The target column disappears");
        ok.Value!.feedback.id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task SubmitFeedback_TrimsSurroundingWhitespaceFromTheBody()
    {
        var dbContext = DbContextFactory.CreateInMemory();

        await FeedbackHandler.SubmitFeedback(
            MakeRequest("   padded feedback   "),
            ClaimsPrincipalBuilder.WithUserId(Guid.NewGuid()),
            new FeedbackRepository(dbContext));

        dbContext.Feedbacks.Single().Body.Should().Be("padded feedback");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\n\t")]
    public async Task SubmitFeedback_WithAnEmptyBody_ReturnsBadRequest(string body)
    {
        var dbContext = DbContextFactory.CreateInMemory();

        var result = await FeedbackHandler.SubmitFeedback(
            MakeRequest(body),
            ClaimsPrincipalBuilder.WithUserId(Guid.NewGuid()),
            new FeedbackRepository(dbContext));

        result.Should().BeOfType<BadRequest<string>>();
        dbContext.Feedbacks.Should().BeEmpty();
    }

    [Fact]
    public async Task SubmitFeedback_WithABodyOverTheLimit_ReturnsBadRequest()
    {
        var dbContext = DbContextFactory.CreateInMemory();
        var tooLong = new string('a', Models.Feedback.MaxBodyLength + 1);

        var result = await FeedbackHandler.SubmitFeedback(
            MakeRequest(tooLong),
            ClaimsPrincipalBuilder.WithUserId(Guid.NewGuid()),
            new FeedbackRepository(dbContext));

        result.Should().BeOfType<BadRequest<string>>();
        dbContext.Feedbacks.Should().BeEmpty();
    }

    [Fact]
    public async Task SubmitFeedback_WithABodyExactlyAtTheLimit_Succeeds()
    {
        var dbContext = DbContextFactory.CreateInMemory();
        var atLimit = new string('a', Models.Feedback.MaxBodyLength);

        var result = await FeedbackHandler.SubmitFeedback(
            MakeRequest(atLimit),
            ClaimsPrincipalBuilder.WithUserId(Guid.NewGuid()),
            new FeedbackRepository(dbContext));

        result.Should().BeOfType<Ok<SubmitFeedbackResponse>>();
        dbContext.Feedbacks.Single().Body.Should().HaveLength(Models.Feedback.MaxBodyLength);
    }

    [Fact]
    public async Task SubmitFeedback_WithNoUserId_ReturnsUnauthorized()
    {
        var dbContext = DbContextFactory.CreateInMemory();

        var result = await FeedbackHandler.SubmitFeedback(
            MakeRequest(),
            ClaimsPrincipalBuilder.WithNoUserId(),
            new FeedbackRepository(dbContext));

        result.Should().BeOfType<UnauthorizedHttpResult>();
        dbContext.Feedbacks.Should().BeEmpty();
    }

    [Fact]
    public async Task SubmitFeedback_CapsOverlongContextFieldsRatherThanRejecting()
    {
        var dbContext = DbContextFactory.CreateInMemory();
        var request = MakeRequest();
        request.screen = new string('s', Models.Feedback.MaxContextFieldLength + 50);
        request.contextJson = new string('c', Models.Feedback.MaxContextJsonLength + 50);

        var result = await FeedbackHandler.SubmitFeedback(
            request,
            ClaimsPrincipalBuilder.WithUserId(Guid.NewGuid()),
            new FeedbackRepository(dbContext));

        result.Should().BeOfType<Ok<SubmitFeedbackResponse>>();
        var stored = dbContext.Feedbacks.Single();
        stored.Screen.Should().HaveLength(Models.Feedback.MaxContextFieldLength);
        stored.ContextJson.Should().HaveLength(Models.Feedback.MaxContextJsonLength);
    }

    [Fact]
    public async Task SubmitFeedback_StoresBlankContextFieldsAsNull()
    {
        var dbContext = DbContextFactory.CreateInMemory();
        var request = MakeRequest();
        request.screen = "   ";
        request.appVersion = null;
        request.platform = "";
        request.osVersion = null;
        request.contextJson = null;

        await FeedbackHandler.SubmitFeedback(
            request,
            ClaimsPrincipalBuilder.WithUserId(Guid.NewGuid()),
            new FeedbackRepository(dbContext));

        var stored = dbContext.Feedbacks.Single();
        stored.Screen.Should().BeNull();
        stored.AppVersion.Should().BeNull();
        stored.Platform.Should().BeNull();
        stored.OsVersion.Should().BeNull();
        stored.ContextJson.Should().BeNull();
    }

    [Fact]
    public async Task SubmitFeedback_WhenTheUserIsOverTheRateLimit_ReturnsTooManyRequests()
    {
        var dbContext = DbContextFactory.CreateInMemory();
        var userId = Guid.NewGuid();
        for (var i = 0; i < FeedbackHandler.RateLimitCount; i++)
        {
            dbContext.Feedbacks.Add(MakeStoredFeedback(userId, DateTime.UtcNow.AddMinutes(-1)));
        }
        await dbContext.SaveChangesAsync();

        var result = await FeedbackHandler.SubmitFeedback(
            MakeRequest(),
            ClaimsPrincipalBuilder.WithUserId(userId),
            new FeedbackRepository(dbContext));

        var statusCode = result.Should().BeOfType<StatusCodeHttpResult>().Subject;
        statusCode.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        dbContext.Feedbacks.Should().HaveCount(FeedbackHandler.RateLimitCount);
    }

    [Fact]
    public async Task SubmitFeedback_IgnoresOlderSubmissionsWhenRateLimiting()
    {
        var dbContext = DbContextFactory.CreateInMemory();
        var userId = Guid.NewGuid();
        var outsideWindow = DateTime.UtcNow - FeedbackHandler.RateLimitWindow - TimeSpan.FromMinutes(5);
        for (var i = 0; i < FeedbackHandler.RateLimitCount; i++)
        {
            dbContext.Feedbacks.Add(MakeStoredFeedback(userId, outsideWindow));
        }
        await dbContext.SaveChangesAsync();

        var result = await FeedbackHandler.SubmitFeedback(
            MakeRequest(),
            ClaimsPrincipalBuilder.WithUserId(userId),
            new FeedbackRepository(dbContext));

        result.Should().BeOfType<Ok<SubmitFeedbackResponse>>();
    }

    [Fact]
    public async Task SubmitFeedback_RateLimitsPerUserNotGlobally()
    {
        var dbContext = DbContextFactory.CreateInMemory();
        var noisyUser = Guid.NewGuid();
        for (var i = 0; i < FeedbackHandler.RateLimitCount; i++)
        {
            dbContext.Feedbacks.Add(MakeStoredFeedback(noisyUser, DateTime.UtcNow.AddMinutes(-1)));
        }
        await dbContext.SaveChangesAsync();

        var result = await FeedbackHandler.SubmitFeedback(
            MakeRequest(),
            ClaimsPrincipalBuilder.WithUserId(Guid.NewGuid()),
            new FeedbackRepository(dbContext));

        result.Should().BeOfType<Ok<SubmitFeedbackResponse>>();
    }
}
