using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VoyageVoyage.Server.Authentication;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

/// <summary>
/// Composes the existing per-resource services into a single dashboard state.
/// Each section runs in its own DI scope (and therefore its own DbContext) so the queries
/// can safely execute in parallel; the slowest query bounds the overall latency.
/// </summary>
public class DashboardService(IServiceScopeFactory scopeFactory, ILogger<DashboardService> logger) : IDashboardService
{
    /// <summary>
    /// SQL command timeout for dashboard queries. Higher than the Npgsql default (30s) because
    /// this endpoint is slower than the others; applied per section scope only, so other routes keep the default.
    /// </summary>
    internal static readonly TimeSpan SqlCommandTimeout = TimeSpan.FromSeconds(45);

    public async Task<DashboardState> GetStateAsync(CancellationToken cancellationToken = default)
    {
        var trips = LoadSectionAsync<IReadOnlyList<Trip>>(
            "trips", (sp, ct) => sp.GetRequiredService<ITripService>().GetAllAsync(ct), cancellationToken);
        var constraints = LoadSectionAsync<TravelConstraints?>(
            "travelConstraints", (sp, ct) => sp.GetRequiredService<ITravelConstraintsService>().GetAsync(ct), cancellationToken);
        // The holiday sections depend on the travel constraints: reuse the result of the section above
        // instead of letting each holiday service query them again (1 query instead of 3).
        // If the constraints failed to load, the holiday sections report Error too: before, they ran the same
        // query and failed with it, and silently falling back to "no constraints" would return incomplete data.
        var publicHolidays = LoadSectionAsync<IReadOnlyList<PublicHoliday>>(
            "publicHolidays", async (sp, ct) =>
                await sp.GetRequiredService<IPublicHolidayService>().GetForCurrentUserAsync(await GetLoadedConstraintsAsync(constraints), ct), cancellationToken);
        var schoolHolidays = LoadSectionAsync<IReadOnlyList<SchoolHoliday>>(
            "schoolHolidays", async (sp, ct) =>
                await sp.GetRequiredService<ISchoolHolidayService>().GetForCurrentUserAsync(await GetLoadedConstraintsAsync(constraints), ct), cancellationToken);
        var personalLeaves = LoadSectionAsync<IReadOnlyList<PersonalLeave>>(
            "personalLeaves", async (sp, ct) => await sp.GetRequiredService<IPersonalLeaveService>().GetForCurrentUserAsync(ct), cancellationToken);
        var noTravelDays = LoadSectionAsync<IReadOnlyList<NoTravelDay>>(
            "noTravelDays", async (sp, ct) => await sp.GetRequiredService<INoTravelDayService>().GetForCurrentUserAsync(ct), cancellationToken);
        var vouchers = LoadSectionAsync<IReadOnlyList<Voucher>>("vouchers", async (sp, ct) =>
        {
            var user = sp.GetRequiredService<ICurrentUserService>().GetCurrentUser()
                ?? throw new InvalidOperationException("No authenticated user is available.");
            return (await sp.GetRequiredService<IVoucherService>().GetUserVouchersAsync(user.Id, ct)).ToList();
        }, cancellationToken);
        var alerts = LoadSectionAsync<IReadOnlyList<AnomalyAlert>>(
            "alerts", (sp, ct) => sp.GetRequiredService<IAnomalyDetectionService>().GetAlertsAsync(AlertStatus.New, ct), cancellationToken);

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

    private static async Task<TravelConstraints?> GetLoadedConstraintsAsync(Task<DashboardSection<TravelConstraints?>> constraints)
    {
        var section = await constraints;
        return section.Status == DashboardSectionStatus.Ok
            ? section.Data
            : throw new InvalidOperationException("Travel constraints could not be loaded.");
    }

    private async Task<DashboardSection<T>> LoadSectionAsync<T>(
        string name,
        Func<IServiceProvider, CancellationToken, Task<T>> load,
        CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();

            // Scoped DbContext: only the queries of this section (and this request) get the longer timeout.
            // InMemory provider (tests) is not relational and has no command timeout.
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            if (db.Database.IsRelational())
                db.Database.SetCommandTimeout(SqlCommandTimeout);

            var data = await load(scope.ServiceProvider, cancellationToken);
            return new DashboardSection<T>(DashboardSectionStatus.Ok, data);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Client disconnected: nobody is waiting for the response, don't report it as a section failure.
            throw;
        }
        catch (Exception ex)
        {
            // Includes SQL command timeouts: the section degrades to Error status.
            logger.LogError(ex, "Failed to load dashboard section {Section}.", name);
            return new DashboardSection<T>(DashboardSectionStatus.Error, default);
        }
    }
}
