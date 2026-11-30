namespace VoyageVoyage.Server.Services;

public interface ICalendarExportService
{
    Task RebuildAsync(string userId);

    string GetBlobName(string userId);
}
