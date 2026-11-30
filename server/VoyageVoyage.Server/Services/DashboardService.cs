using Microsoft.Extensions.DependencyInjection;
using VoyageVoyage.Server.Authentication;
using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

/// <summary>
/// Composes the existing per-resource services into a single dashboard state.
/// Each section runs in its own DI scope (and therefore its own DbContext) so the queries
/// can safely execute in parallel; the slowest query bounds the overall latency.
/// </summary>
public class DashboardService(IServiceScopeFactory scopeFactory, ILogger<DashboardService> logger) : IDashboardService
{
    public async Task<DashboardState> GetStateAsync(CancellationToken cancellationToken = default)
    {
        var trips = LoadSectionAsync<IReadOnlyList<Trip>>(
            "trips", sp => sp.GetRequiredService<ITripService>().GetAllAsync());
        var constraints = LoadSectionAsync<TravelConstraints?>(
            "travelConstraints", sp => sp.GetRequiredService<ITravelConstraintsService>().GetAsync());
        var publicHolidays = LoadSectionAsync<IReadOnlyList<PublicHoliday>>(
            "publicHolidays", async sp => await sp.GetRequiredService<IPublicHolidayService>().GetForCurrentUserAsync());
        var schoolHolidays = LoadSectionAsync<IReadOnlyList<SchoolHoliday>>(
            "schoolHolidays", async sp => await sp.GetRequiredService<ISchoolHolidayService>().GetForCurrentUserAsync());
        var personalLeaves = LoadSectionAsync<IReadOnlyList<PersonalLeave>>(
            "personalLeaves", async sp => await sp.GetRequiredService<IPersonalLeaveService>().GetForCurrentUserAsync());
        var noTravelDays = LoadSectionAsync<IReadOnlyList<NoTravelDay>>(
            "noTravelDays", async sp => await sp.GetRequiredService<INoTravelDayService>().GetForCurrentUserAsync());
        var vouchers = LoadSectionAsync<IReadOnlyList<Voucher>>("vouchers", async sp =>
        {
            var user = sp.GetRequiredService<ICurrentUserService>().GetCurrentUser()
                ?? throw new InvalidOperationException("No authenticated user is available.");
            return (await sp.GetRequiredService<IVoucherService>().GetUserVouchersAsync(user.Id)).ToList();
        });
        var alerts = LoadSectionAsync<IReadOnlyList<AnomalyAlert>>(
            "alerts", sp => sp.GetRequiredService<IAnomalyDetectionService>().GetAlertsAsync(AlertStatus.New, cancellationToken));

        await Task.WhenAll(trips, constraints, publicHolidays, schoolHolidays, personalLeaves, noTravelDays, vouchers, alerts);

        return new DashboardState(
            trips.Result,
            constraints.Result,
            publicHolidays.Result,
            schoolHolidays.Result,
            personalLeaves.Result,
            noTravelDays.Result,
            vouchers.Result,
            alerts.Result);
    }

    private async Task<DashboardSection<T>> LoadSectionAsync<T>(string name, Func<IServiceProvider, Task<T>> load)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var data = await load(scope.ServiceProvider);
            return new DashboardSection<T>(DashboardSectionStatus.Ok, data);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load dashboard section {Section}.", name);
            return new DashboardSection<T>(DashboardSectionStatus.Error, default);
        }
    }
}
