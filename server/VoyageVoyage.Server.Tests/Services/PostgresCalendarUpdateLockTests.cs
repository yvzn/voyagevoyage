using Microsoft.EntityFrameworkCore;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Services;
using Xunit;

namespace VoyageVoyage.Server.Tests.Services;

public class PostgresCalendarUpdateLockTests
{
    [PostgresFact]
    public async Task ExecuteAsync_SerializesSameUserAcrossConnectionsAndReleasesAfterFailure()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("CALENDAR_TEST_POSTGRES"))
            .Options;
        await using var firstDb = new ApplicationDbContext(options);
        await using var secondDb = new ApplicationDbContext(options);
        await using var otherDb = new ApplicationDbContext(options);
        var firstLock = new PostgresCalendarUpdateLock(firstDb);
        var secondLock = new PostgresCalendarUpdateLock(secondDb);
        var otherLock = new PostgresCalendarUpdateLock(otherDb);
        var firstEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var timeout = TimeSpan.FromSeconds(10);

        var first = firstLock.ExecuteAsync<bool>("user-1", async () =>
        {
            firstEntered.SetResult();
            await releaseFirst.Task;
            throw new InvalidOperationException("test failure");
        });

        try
        {
            await firstEntered.Task.WaitAsync(timeout);
            var second = secondLock.ExecuteAsync("user-1", () =>
            {
                secondEntered.SetResult();
                return Task.FromResult(true);
            });
            await otherLock.ExecuteAsync("user-2", () => Task.FromResult(true)).WaitAsync(timeout);
            await Task.Delay(250);
            Assert.False(secondEntered.Task.IsCompleted);

            releaseFirst.SetResult();
            await Assert.ThrowsAsync<InvalidOperationException>(() => first);
            await second.WaitAsync(timeout);
            Assert.True(secondEntered.Task.IsCompleted);
        }
        finally
        {
            releaseFirst.TrySetResult();
        }
    }

    private sealed class PostgresFactAttribute : FactAttribute
    {
        public PostgresFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CALENDAR_TEST_POSTGRES")))
                Skip = "Set CALENDAR_TEST_POSTGRES to run PostgreSQL integration tests.";
        }
    }
}
