namespace VoyageVoyage.Server.Services;

public interface ICalendarExportService
{
    Task RebuildAsync(string userId);

    // The caller must hold the user's calendar update lock.
    Task DeleteAsync(string token);
}
