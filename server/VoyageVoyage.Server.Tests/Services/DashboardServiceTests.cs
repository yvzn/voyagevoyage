using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using VoyageVoyage.Server.Authentication;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Models;
using VoyageVoyage.Server.Services;

namespace VoyageVoyage.Server.Tests.Services;

public class DashboardServiceTests
{
    private const string UserId = "test-user";

    private static (DashboardService service, ServiceProvider provider) CreateService(Action<IServiceCollection>? configure = null)
    {
        var dbName = Guid.NewGuid().ToString();
        var currentUserService = Substitute.For<ICurrentUserService>();
        currentUserService.GetCurrentUser().Returns(new CurrentUser(UserId, "Test", "test@example.com"));

        var services = new ServiceCollection();
        services.AddDbContext<ApplicationDbContext>(o => o.UseInMemoryDatabase(dbName));
        services.AddSingleton(currentUserService);
        services.AddSingleton(Substitute.For<ICalendarExportService>());
        services.AddLogging();
        services.AddScoped<ITripService, TripService>();
        services.AddScoped<ITravelConstraintsService, TravelConstraintsService>();
        services.AddScoped<IPublicHolidayService, PublicHolidayService>();
        services.AddScoped<ISchoolHolidayService, SchoolHolidayService>();
        services.AddScoped<IPersonalLeaveService, PersonalLeaveService>();
        services.AddScoped<INoTravelDayService, NoTravelDayService>();
        services.AddScoped<IVoucherService, VoucherService>();
        services.AddScoped<IAnomalyDetectionService, AnomalyDetectionService>();
        configure?.Invoke(services);

        var provider = services.BuildServiceProvider();
        var service = new DashboardService(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<DashboardService>.Instance);
        return (service, provider);
    }

    [Fact]
    public async Task GetStateAsync_ReturnsAllSectionsWithOkStatus()
    {
        var (service, _) = CreateService();

        var state = await service.GetStateAsync();

        Assert.Equal(DashboardSectionStatus.Ok, state.Trips.Status);
        Assert.Equal(DashboardSectionStatus.Ok, state.TravelConstraints.Status);
        Assert.Equal(DashboardSectionStatus.Ok, state.PublicHolidays.Status);
        Assert.Equal(DashboardSectionStatus.Ok, state.SchoolHolidays.Status);
        Assert.Equal(DashboardSectionStatus.Ok, state.PersonalLeaves.Status);
        Assert.Equal(DashboardSectionStatus.Ok, state.NoTravelDays.Status);
        Assert.Equal(DashboardSectionStatus.Ok, state.Vouchers.Status);
        Assert.Equal(DashboardSectionStatus.Ok, state.Alerts.Status);
        Assert.Empty(state.Trips.Data!);
        Assert.Null(state.TravelConstraints.Data);
    }

    [Fact]
    public async Task GetStateAsync_ReturnsDataOfTheCurrentUser()
    {
        var (service, provider) = CreateService();

        using (var scope = provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Trips.Add(new Trip { Id = "t1", UserId = UserId, StartDate = new DateOnly(2030, 1, 1), EndDate = new DateOnly(2030, 1, 2), Destination = "Paris", Status = TripStatus.Planned });
            db.Trips.Add(new Trip { Id = "t2", UserId = "someone-else", StartDate = new DateOnly(2030, 1, 1), EndDate = new DateOnly(2030, 1, 2), Destination = "Rome", Status = TripStatus.Planned });
            await db.SaveChangesAsync();
        }

        var state = await service.GetStateAsync();

        var trip = Assert.Single(state.Trips.Data!);
        Assert.Equal("t1", trip.Id);
    }

    [Fact]
    public async Task GetStateAsync_ReportsFailingSectionWithoutFailingOthers()
    {
        var failingTrips = Substitute.For<ITripService>();
        failingTrips.GetAllAsync(Arg.Any<CancellationToken>()).Returns<Task<IReadOnlyList<Trip>>>(_ => throw new InvalidOperationException("boom"));
        var (service, _) = CreateService(services => services.AddScoped(_ => failingTrips));

        var state = await service.GetStateAsync();

        Assert.Equal(DashboardSectionStatus.Error, state.Trips.Status);
        Assert.Null(state.Trips.Data);
        Assert.Equal(DashboardSectionStatus.Ok, state.TravelConstraints.Status);
        Assert.Equal(DashboardSectionStatus.Ok, state.Vouchers.Status);
        Assert.Equal(DashboardSectionStatus.Ok, state.Alerts.Status);
    }

    [Fact]
    public async Task GetStateAsync_PropagatesCallerCancellationToSections()
    {
        var token = default(CancellationToken);
        var blockingTrips = Substitute.For<ITripService>();
        blockingTrips.GetAllAsync(Arg.Any<CancellationToken>()).Returns(async ci =>
        {
            token = ci.Arg<CancellationToken>();
            await Task.Delay(Timeout.Infinite, token);
            return (IReadOnlyList<Trip>)[];
        });
        var (service, _) = CreateService(services => services.AddScoped(_ => blockingTrips));
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetStateAsync(cts.Token));

        Assert.True(token.CanBeCanceled);
        Assert.True(token.IsCancellationRequested);
    }
}
