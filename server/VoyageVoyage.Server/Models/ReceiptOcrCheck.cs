namespace VoyageVoyage.Server.Models;

/// <summary>
/// Result of cross-checking an uploaded meal, train or hotel receipt against its expense with OCR.
/// Only returned (on upload) when the receipt reliably shows a value that differs
/// from what the user entered. Not persisted.
/// </summary>
public sealed record ReceiptOcrCheck(IReadOnlyList<ReceiptOcrMismatch> Mismatches);

public enum ReceiptOcrField
{
    Date,
    Amount,
}

/// <param name="Field">Which expense field differs from the receipt.</param>
/// <param name="ExpenseValue">Value entered by the user (date: yyyy-MM-dd, amount: invariant decimal).</param>
/// <param name="ReceiptValue">Value read on the receipt, same format.</param>
public sealed record ReceiptOcrMismatch(ReceiptOcrField Field, string ExpenseValue, string ReceiptValue);
