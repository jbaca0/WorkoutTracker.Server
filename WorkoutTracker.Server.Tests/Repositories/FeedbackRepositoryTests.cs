using FluentAssertions;
using WorkoutTracker.Server.Enums;
using WorkoutTracker.Server.Models.Repositories;
using WorkoutTracker.Server.Tests.Helpers;
using Xunit;

namespace WorkoutTracker.Server.Tests.Repositories;

public class FeedbackRepositoryTests
{
    private static WorkoutTracker.Server.DomainObjects.Feedback MakeFeedback(
        Guid userId, string body = "Something is broken", DateTime? createdAt = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Body = body,
            Type = FeedbackType.Bug,
            Screen = "/workout/123",
            AppVersion = "1.0.0",
            Platform = "ios",
            CreatedAt = createdAt ?? DateTime.UtcNow,
            Status = FeedbackStatus.New
        };

    [Fact]
    public async Task AddAsync_PersistsTheFeedbackAndReturnsIt()
    {
        var dbContext = DbContextFactory.CreateInMemory();
        var repository = new FeedbackRepository(dbContext);
        var userId = Guid.NewGuid();

        var saved = await repository.AddAsync(MakeFeedback(userId));

        saved.Id.Should().NotBeEmpty();
        saved.UserId.Should().Be(userId);
        saved.Body.Should().Be("Something is broken");
        dbContext.Feedbacks.Should().ContainSingle();
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsTheMatchingFeedback()
    {
        var dbContext = DbContextFactory.CreateInMemory();
        var repository = new FeedbackRepository(dbContext);
        var saved = await repository.AddAsync(MakeFeedback(Guid.NewGuid(), "Target column collapses"));

        var found = await repository.GetByIdAsync(saved.Id);

        found.Should().NotBeNull();
        found!.Body.Should().Be("Target column collapses");
        found.Screen.Should().Be("/workout/123");
    }

    [Fact]
    public async Task GetByIdAsync_WithAnUnknownId_ReturnsNull()
    {
        var dbContext = DbContextFactory.CreateInMemory();
        var repository = new FeedbackRepository(dbContext);

        var found = await repository.GetByIdAsync(Guid.NewGuid());

        found.Should().BeNull();
    }

    [Fact]
    public async Task CountByUserSinceAsync_CountsOnlyThatUsersRowsInsideTheWindow()
    {
        var dbContext = DbContextFactory.CreateInMemory();
        var repository = new FeedbackRepository(dbContext);
        var userId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        await repository.AddAsync(MakeFeedback(userId, createdAt: now.AddMinutes(-10)));
        await repository.AddAsync(MakeFeedback(userId, createdAt: now.AddMinutes(-20)));
        await repository.AddAsync(MakeFeedback(userId, createdAt: now.AddHours(-5)));
        await repository.AddAsync(MakeFeedback(Guid.NewGuid(), createdAt: now.AddMinutes(-5)));

        var count = await repository.CountByUserSinceAsync(userId, now.AddHours(-1));

        count.Should().Be(2);
    }
}
