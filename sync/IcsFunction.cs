using Azure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Services;

namespace VoyageVoyage.Sync;

public class IcsFunction(
    ApplicationDbContext db,
    Azure.Storage.Blobs.BlobServiceClient blobServiceClient,
    ICalendarExportService calendarExportService,
    ILogger<IcsFunction> logger)
{
    [Function("Ics")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "ics/{token}.ics")] HttpRequest request,
        string token,
        CancellationToken cancellationToken)
    {
        var subscription = await db.CalendarSubscriptions
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Token == token, cancellationToken);
        if (subscription is null)
            return new NotFoundResult();

        var blob = blobServiceClient
            .GetBlobContainerClient(AzureBlobCalendarExportService.ContainerName)
            .GetBlobClient(calendarExportService.GetBlobName(subscription.UserId));

        try
        {
            var properties = await blob.GetPropertiesAsync(cancellationToken: cancellationToken);
            var etag = properties.Value.ETag.ToString();
            request.HttpContext.Response.Headers.ETag = etag;
            request.HttpContext.Response.Headers.CacheControl = "private, max-age=3600, must-revalidate";
            if (request.Headers.IfNoneMatch.Any(value =>
                    string.Equals(value?.Trim(), etag, StringComparison.Ordinal)
                    || string.Equals(value?.Trim(), "*", StringComparison.Ordinal)))
            {
                return new StatusCodeResult(StatusCodes.Status304NotModified);
            }

            var result = await blob.DownloadContentAsync(cancellationToken);
            return new FileContentResult(
                result.Value.Content.ToArray(),
                "text/calendar; charset=utf-8");
        }
        catch (RequestFailedException ex) when (ex.Status == StatusCodes.Status404NotFound)
        {
            logger.LogWarning("Calendar blob for subscription was not found.");
            return new NotFoundResult();
        }
    }
}
