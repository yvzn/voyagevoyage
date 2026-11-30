namespace VoyageVoyage.Server.Models;

/// <summary>Outcome of loading one section of the dashboard state.</summary>
public enum DashboardSectionStatus
{
    Ok,
    Error,
}

/// <summary>
/// One independently loaded section of the dashboard state.
/// <see cref="Data"/> is only meaningful when <see cref="Status"/> is <see cref="DashboardSectionStatus.Ok"/>.
/// </summary>
public sealed record DashboardSection<T>(DashboardSectionStatus Status, T? Data);

/// <summary>
/// Everything the dashboard needs on first load. Each section is returned with its own status
/// so a failing source does not fail the whole response.
/// </summary>
public sealed record DashboardState(
    DashboardSection<IReadOnlyList<Trip>> Trips,
    DashboardSection<TravelConstraints?> TravelConstraints,
    DashboardSection<IReadOnlyList<PublicHoliday>> PublicHolidays,
    DashboardSection<IReadOnlyList<SchoolHoliday>> SchoolHolidays,
    DashboardSection<IReadOnlyList<PersonalLeave>> PersonalLeaves,
    DashboardSection<IReadOnlyList<NoTravelDay>> NoTravelDays,
    DashboardSection<IReadOnlyList<Voucher>> Vouchers,
    DashboardSection<IReadOnlyList<AnomalyAlert>> Alerts);
