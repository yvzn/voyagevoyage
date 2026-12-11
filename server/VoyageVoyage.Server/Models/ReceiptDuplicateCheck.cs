namespace VoyageVoyage.Server.Models;

/// <summary>
/// Result of comparing an uploaded receipt with the user's existing receipts.
/// Only returned (on upload) when at least one match is found. Not persisted.
/// </summary>
public sealed record ReceiptDuplicateCheck(IReadOnlyList<ReceiptDuplicateMatch> Matches);

public enum ReceiptDuplicateReason
{
    /// <summary>Same file content (SHA-256), whatever the file name.</summary>
    SameFile,

    /// <summary>Same file name (case-insensitive), different or unknown content.</summary>
    SameFileName,
}

/// <param name="ReceiptId">The existing receipt that matches.</param>
/// <param name="ExpenseId">The expense the existing receipt is linked to.</param>
/// <param name="FileName">File name of the existing receipt.</param>
/// <param name="UploadedAt">When the existing receipt was uploaded.</param>
/// <param name="Reason">Why it is considered a duplicate.</param>
public sealed record ReceiptDuplicateMatch(
    string ReceiptId,
    string ExpenseId,
    string FileName,
    DateTimeOffset UploadedAt,
    ReceiptDuplicateReason Reason);
