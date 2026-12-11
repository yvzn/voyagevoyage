using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace VoyageVoyage.Server.Models;

/// <summary>
/// Represents a receipt (justificatif) file linked to an expense or a trip.
/// Metadata is stored in Cosmos DB; the binary file is stored in Azure Blob Storage.
/// </summary>
public class Receipt
{
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// The identifier of the user who owns this receipt.
    /// Used to scope receipts to the authenticated user. Not exposed in the API response.
    /// </summary>
    [JsonIgnore]
    public string UserId { get; set; } = string.Empty;

    /// <summary>Whether this receipt is linked to an expense or a trip.</summary>
    public ReceiptLinkedEntityType LinkedEntityType { get; set; }

    /// <summary>The identifier of the linked expense or trip.</summary>
    public string LinkedEntityId { get; set; } = string.Empty;

    /// <summary>The original file name as provided by the uploader.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>The MIME content type of the file (e.g. "application/pdf", "image/jpeg").</summary>
    public string ContentType { get; set; } = string.Empty;

    /// <summary>The blob name used to store the file in Azure Blob Storage.</summary>
    [JsonIgnore]
    public string BlobName { get; set; } = string.Empty;

    /// <summary>The UTC timestamp when the receipt was uploaded.</summary>
    public DateTimeOffset UploadedAt { get; set; }

    /// <summary>
    /// Lowercase hex SHA-256 of the file content, used to detect duplicate uploads.
    /// Null for receipts uploaded before hashing existed, until the startup backfill fills it.
    /// </summary>
    [JsonIgnore]
    public string? ContentHash { get; set; }

    /// <summary>
    /// Duplicate check result, only set in the upload response when the user already has a receipt
    /// with the same content or file name. Not persisted; omitted from JSON when null.
    /// </summary>
    [NotMapped]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReceiptDuplicateCheck? DuplicateCheck { get; set; }

    /// <summary>
    /// OCR cross-check result, only set in the upload response of a meal, train or hotel receipt that
    /// does not match its expense. Not persisted; omitted from JSON when null.
    /// </summary>
    [NotMapped]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReceiptOcrCheck? OcrCheck { get; set; }
}
