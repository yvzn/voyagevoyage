using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

/// <summary>
/// Provides access to public holidays for the current user.
/// </summary>
public interface IPublicHolidayService
{
    /// <summary>
    /// Returns all public holidays visible to the current user:
    /// system-imported holidays for the user's configured regions, plus user-imported (ICS) holidays.
    /// </summary>
    Task<List<PublicHoliday>> GetForCurrentUserAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Same as <see cref="GetForCurrentUserAsync(CancellationToken)"/> but uses already-loaded travel constraints
    /// instead of querying them again (<c>null</c> means the user has no constraints configured).
    /// </summary>
    Task<List<PublicHoliday>> GetForCurrentUserAsync(TravelConstraints? constraints, CancellationToken cancellationToken = default);

    /// <summary>
    /// Imports public holidays from an ICS file for the current user.
    /// Existing user-imported holidays are replaced.
    /// </summary>
    Task ImportIcsAsync(Stream icsContent);
}
