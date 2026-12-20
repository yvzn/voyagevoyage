using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

/// <summary>
/// Provides access to school holidays for the current user.
/// </summary>
public interface ISchoolHolidayService
{
    /// <summary>
    /// Returns all school holidays visible to the current user:
    /// system-imported periods for the user's configured zones, plus user-imported (ICS) periods.
    /// </summary>
    Task<List<SchoolHoliday>> GetForCurrentUserAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Same as <see cref="GetForCurrentUserAsync(CancellationToken)"/> but uses already-loaded travel constraints
    /// instead of querying them again (<c>null</c> means the user has no constraints configured).
    /// </summary>
    Task<List<SchoolHoliday>> GetForCurrentUserAsync(TravelConstraints? constraints, CancellationToken cancellationToken = default);

    /// <summary>
    /// Imports school holidays from an ICS file for the current user.
    /// Existing user-imported school holidays are replaced.
    /// </summary>
    Task ImportIcsAsync(Stream icsContent);
}
