using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using VoyageVoyage.Server.Authentication;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Models;
using VoyageVoyage.Server.Services;
using Xunit;

namespace VoyageVoyage.Server.Tests.Services;

public class CalendarSubscriptionServiceTests
{
    [Fact]
    public async Task GetOrCreateAsync_ReusesTokenAndRebuildsCalendarOnlyOnCreate()
    {
        var (service, db, exporter) = CreateService();

        var first = await service.GetOrCreateAsync();
        var second = await service.GetOrCreateAsync();

        Assert.Equal(first.Url, second.Url);
        Assert.StartsWith("https://sync.example/api/ics/", first.Url);
        Assert.EndsWith(".ics", first.Url);
        Assert.Equal(64, Uri.UnescapeDataString(first.Url.Split('/').Last().Split('.')[0]).Length);
        Assert.Single(await db.CalendarSubscriptions.ToListAsync());
        await exporter.Received(1).RebuildAsync("user-1");
    }

    [Fact]
    public async Task RegenerateAsync_RevokesPreviousToken()
    {
        var (service, _, exporter) = CreateService();
        var first = await service.GetOrCreateAsync();

        var regenerated = await service.RegenerateAsync();

        Assert.NotEqual(first.Url, regenerated.Url);
        var oldToken = first.Url.Split('/').Last().Split('.')[0];
        await exporter.Received(1).DeleteAsync(oldToken);
    }

    [Fact]
    public async Task RegenerateAsync_DoesNotDeleteOldBlobWhenRebuildFails()
    {
        var (service, _, exporter) = CreateService();
        await service.GetOrCreateAsync();
        exporter.RebuildAsync("user-1").ThrowsAsync(new InvalidOperationException("storage unavailable"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RegenerateAsync());

        await exporter.DidNotReceive().DeleteAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task RegenerateAsync_WithoutExistingSubscriptionDoesNotDeleteBlob()
    {
        var (service, _, exporter) = CreateService();

        await service.RegenerateAsync();

        await exporter.Received(1).RebuildAsync("user-1");
        await exporter.DidNotReceive().DeleteAsync(Arg.Any<string>());
    }

    private static (
        CalendarSubscriptionService Service,
        ApplicationDbContext Db,
        ICalendarExportService Exporter) CreateService()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new ApplicationDbContext(options);
        var currentUser = Substitute.For<ICurrentUserService>();
        currentUser.GetCurrentUser().Returns(new CurrentUser("user-1", "Test", "test@example.com"));
        var exporter = Substitute.For<ICalendarExportService>();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["CalendarSync:BaseUrl"] = "https://sync.example",
            })
            .Build();
        var service = new CalendarSubscriptionService(db, currentUser, exporter, new PassThroughCalendarUpdateLock(), configuration);
        return (service, db, exporter);
    }

    private sealed class PassThroughCalendarUpdateLock : ICalendarUpdateLock
    {
        public Task<T> ExecuteAsync<T>(string userId, Func<Task<T>> action) => action();
    }
}
