using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.EntityFrameworkCore;
using VoyageVoyage.Server.Authentication;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

/// <summary>
/// Azure Blob Storage + Cosmos DB implementation of <see cref="IReceiptService"/>.
/// Binary files are stored in Azure Blob Storage; metadata is stored in Cosmos DB.
/// All operations are scoped to the authenticated user.
/// </summary>
public class AzureBlobReceiptService(
    ApplicationDbContext db,
    BlobServiceClient blobServiceClient,
    ICurrentUserService currentUserService,
    ITripAnalysisQueue tripAnalysisQueue,
    IEnumerable<IReceiptOcrCheckService> receiptOcrCheckServices) : IReceiptService
{
    private const string ContainerName = "receipts";

    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf",
        "image/jpeg",
        "image/png",
        "image/gif",
        "image/webp",
        "image/tiff",
    };

    private string GetCurrentUserId()
    {
        var user = currentUserService.GetCurrentUser()
            ?? throw new InvalidOperationException("No authenticated user is available.");
        return user.Id;
    }

    private BlobContainerClient GetContainerClient()
        => blobServiceClient.GetBlobContainerClient(ContainerName);

    public async Task<Receipt?> UploadForExpenseAsync(string expenseId, IFormFile file)
    {
        var userId = GetCurrentUserId();

        var expense = await db.Expenses
            .Where(e => e.Id == expenseId && e.UserId == userId)
            .FirstOrDefaultAsync();

        if (expense is null)
            return null;

        var receipt = await UploadAsync(userId, ReceiptLinkedEntityType.Expense, expenseId, file);
        tripAnalysisQueue.Enqueue(userId, expense.TripId);

        // Duplicate warning only: the receipt is kept either way.
        receipt.DuplicateCheck = await ReceiptDuplicateDetector.FindAsync(db, receipt);

        // Saved first: the OCR cross-check only informs the user, it never blocks the upload.
        // Each check handles one expense category and returns null for the others.
        foreach (var ocrCheckService in receiptOcrCheckServices)
        {
            receipt.OcrCheck = await ocrCheckService.CheckAsync(expense, file, receipt.ContentType);
            if (receipt.OcrCheck is not null)
                break;
        }
        return receipt;
    }

    public async Task<IReadOnlyList<Receipt>> GetAllByExpenseAsync(string expenseId)
    {
        var userId = GetCurrentUserId();
        return await db.Receipts
            .Where(r => r.LinkedEntityId == expenseId && r.LinkedEntityType == ReceiptLinkedEntityType.Expense && r.UserId == userId)
            .ToListAsync();
    }

    public async Task<(Stream Content, string ContentType, string FileName)?> DownloadAsync(string id)
    {
        var userId = GetCurrentUserId();
        var receipt = await db.Receipts
            .Where(r => r.Id == id && r.UserId == userId)
            .FirstOrDefaultAsync();

        if (receipt is null)
            return null;

        var container = GetContainerClient();
        var blob = container.GetBlobClient(receipt.BlobName);

        var download = await blob.DownloadStreamingAsync();
        return (download.Value.Content, receipt.ContentType, receipt.FileName);
    }

    public async Task<bool> DeleteAsync(string id)
    {
        var userId = GetCurrentUserId();
        var receipt = await db.Receipts
            .Where(r => r.Id == id && r.UserId == userId)
            .FirstOrDefaultAsync();

        if (receipt is null)
            return false;

        var tripId = await db.Expenses
            .Where(e => e.Id == receipt.LinkedEntityId && e.UserId == userId)
            .Select(e => e.TripId)
            .FirstOrDefaultAsync();

        // Delete binary from blob storage first, then remove metadata from Cosmos DB.
        var container = GetContainerClient();
        var blob = container.GetBlobClient(receipt.BlobName);
        await blob.DeleteIfExistsAsync();

        db.Receipts.Remove(receipt);
        await db.SaveChangesAsync();

        if (tripId is not null)
            tripAnalysisQueue.Enqueue(userId, tripId);

        return true;
    }

    private async Task<Receipt> UploadAsync(
        string userId,
        ReceiptLinkedEntityType entityType,
        string entityId,
        IFormFile file)
    {
        var contentType = file.ContentType;
        if (!AllowedContentTypes.Contains(contentType))
        {
            // Fall back to extension-based detection for browsers that omit Content-Type.
            contentType = GetContentTypeFromExtension(Path.GetExtension(file.FileName));
        }

        var uploadedAt = DateTimeOffset.UtcNow;
        var blobName = $"{userId}/{uploadedAt.Year}/{uploadedAt.Month:00}/{Guid.NewGuid()}{Path.GetExtension(file.FileName)}";

        var container = GetContainerClient();
        await container.CreateIfNotExistsAsync(PublicAccessType.None);

        string contentHash;
        await using (var hashStream = file.OpenReadStream())
            contentHash = await ReceiptHash.ComputeAsync(hashStream);

        var blob = container.GetBlobClient(blobName);
        await using var stream = file.OpenReadStream();
        await blob.UploadAsync(stream, new BlobHttpHeaders { ContentType = contentType });

        var receipt = new Receipt
        {
            Id = Guid.NewGuid().ToString(),
            UserId = userId,
            LinkedEntityType = entityType,
            LinkedEntityId = entityId,
            FileName = file.FileName,
            ContentType = contentType,
            BlobName = blobName,
            UploadedAt = uploadedAt,
            ContentHash = contentHash,
        };

        db.Receipts.Add(receipt);
        await db.SaveChangesAsync();
        return receipt;
    }

    private static string GetContentTypeFromExtension(string extension)
        => extension.ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".tif" or ".tiff" => "image/tiff",
            _ => "application/octet-stream",
        };
}
