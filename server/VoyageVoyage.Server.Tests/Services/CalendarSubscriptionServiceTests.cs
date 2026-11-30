using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using VoyageVoyage.Server.Authentication;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Models;
using VoyageVoyage.Server.Services;
using Xunit;

namespace VoyageVoyage.Server.Tests.Services;

public class CalendarSubscriptionServiceTests
{
    [Fact]
    public async Task GetOrCreateAsync_ReusesTokenAndRebuildsCalendar()
    {
        var (service, db, exporter) = CreateService();

        var first = await service.GetOrCreateAsync();
        var second = await service.GetOrCreateAsync();

        Assert.Equal(first.Url, second.Url);
        Assert.StartsWith("https://sync.example/api/ics/", first.Url);
        Assert.EndsWith(".ics?code=function-key", first.Url);
        Assert.Equal(64, Uri.UnescapeDataString(first.Url.Split('/').Last().Split('.')[0]).Length);
        Assert.Single(await db.CalendarSubscriptions.ToListAsync());
        await exporter.Received(2).RebuildAsync("user-1");
    }

    [Fact]
    public async Task RegenerateAsync_RevokesPreviousToken()
    {
        var (service, _, _) = CreateService();
        var first = await service.GetOrCreateAsync();

        var regenerated = await service.RegenerateAsync();

        Assert.NotEqual(first.Url, regenerated.Url);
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
                ["CalendarSync:FunctionKey"] = "function-key",
            })
            .Build();
        var service = new CalendarSubscriptionService(db, currentUser, exporter, configuration);
        return (service, db, exporter);
    }
}
