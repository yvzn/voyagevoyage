using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

/// <summary>
/// Aggregates the data needed by the dashboard in a single call.
/// </summary>
public interface IDashboardService
{
    /// <summary>
    /// Loads all dashboard sections in parallel. A failing section is reported with an
    /// <see cref="DashboardSectionStatus.Error"/> status instead of failing the whole call.
    /// </summary>
    Task<DashboardState> GetStateAsync(CancellationToken cancellationToken = default);
}
