using Microsoft.EntityFrameworkCore;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

/// <summary>
/// Finds the user's existing receipts that look like a duplicate of a newly uploaded one:
/// same content hash, or same file name (case-insensitive). Searches all of the user's receipts,
/// on any trip or expense, including the same expense.
/// </summary>
public static class ReceiptDuplicateDetector
{
    public static async Task<ReceiptDuplicateCheck?> FindAsync(
        ApplicationDbContext db,
        Receipt receipt,
        CancellationToken cancellationToken = default)
    {
        var hash = receipt.ContentHash;
        var fileName = receipt.FileName.ToLower();

        var candidates = await db.Receipts
            .Where(r => r.UserId == receipt.UserId && r.Id != receipt.Id)
            .Where(r => (hash != null && r.ContentHash == hash) || r.FileName.ToLower() == fileName)
            .OrderBy(r => r.UploadedAt)
            .Select(r => new { r.Id, r.LinkedEntityId, r.FileName, r.UploadedAt, r.ContentHash })
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0)
            return null;

        var matches = candidates
            .Select(r => new ReceiptDuplicateMatch(
                r.Id,
                r.LinkedEntityId,
                r.FileName,
                r.UploadedAt,
                hash is not null && r.ContentHash == hash
                    ? ReceiptDuplicateReason.SameFile
                    : ReceiptDuplicateReason.SameFileName))
            .ToList();

        return new ReceiptDuplicateCheck(matches);
    }
}
