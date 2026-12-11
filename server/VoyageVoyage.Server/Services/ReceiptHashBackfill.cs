using Azure;
using Azure.Storage.Blobs;
using Microsoft.EntityFrameworkCore;
using VoyageVoyage.Server.Data;

namespace VoyageVoyage.Server.Services;

/// <summary>
/// One-off backfill of <see cref="Models.Receipt.ContentHash"/> for receipts uploaded before hashing existed.
/// Downloads each file once, hashes it and stores the hash. Only touches rows whose hash is null,
/// so it is safe to run on every startup: once done, it finds nothing to do.
/// A receipt whose file cannot be read is logged and skipped (it keeps a null hash).
/// </summary>
public class ReceiptHashBackfill(
    ApplicationDbContext db,
    BlobServiceClient blobServiceClient,
    ILogger<ReceiptHashBackfill> logger)
{
    private const string ContainerName = "receipts";
    internal const int BatchSize = 50;

    public async Task<(int Hashed, int Skipped)> RunAsync(CancellationToken cancellationToken = default)
    {
        var container = blobServiceClient.GetBlobContainerClient(ContainerName);
        var hashed = 0;
        var skipped = 0;
        string? lastId = null;

        while (!cancellationToken.IsCancellationRequested)
        {
            // Keyset paging on Id, so skipped receipts (still null) are not read again in this run.
            var batch = await db.Receipts
                .Where(r => r.ContentHash == null)
                .Where(r => lastId == null || string.Compare(r.Id, lastId) > 0)
                .OrderBy(r => r.Id)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);

            if (batch.Count == 0)
                break;

            foreach (var receipt in batch)
            {
                try
                {
                    var download = await container.GetBlobClient(receipt.BlobName)
                        .DownloadStreamingAsync(cancellationToken: cancellationToken);
                    await using var content = download.Value.Content;
                    receipt.ContentHash = await ReceiptHash.ComputeAsync(content, cancellationToken);
                    hashed++;
                }
                catch (RequestFailedException ex)
                {
                    skipped++;
                    logger.LogWarning(ex, "Receipt {ReceiptId}: could not read blob {BlobName} to compute its hash, skipped.",
                        receipt.Id, receipt.BlobName);
                }
            }

            await db.SaveChangesAsync(cancellationToken);
            lastId = batch[^1].Id;
        }

        if (hashed > 0 || skipped > 0)
            logger.LogInformation("Receipt hash backfill: {Hashed} hashed, {Skipped} skipped.", hashed, skipped);

        return (hashed, skipped);
    }
}
