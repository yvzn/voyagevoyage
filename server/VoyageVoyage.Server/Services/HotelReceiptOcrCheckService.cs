using System.Globalization;
using Microsoft.Extensions.Options;
using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

/// <summary>
/// Cross-checks a hotel receipt (hotel invoice or booking site receipt, PDF) against its expense.
/// A hotel expense is one entry per stay: its date may be any day from check-in to check-out
/// (usually check-in, sometimes the invoice date), its amount is the total incl. taxes.
/// The PDF text layer is read, not OCR'd, so there is no confidence threshold.
/// </summary>
public sealed class HotelReceiptOcrCheckService(
    HttpClient httpClient,
    IOptions<ReceiptOcrOptions> options,
    ILogger<HotelReceiptOcrCheckService> logger) : IReceiptOcrCheckService
{
    private readonly ReceiptOcrOptions settings = options.Value;

    public async Task<ReceiptOcrCheck?> CheckAsync(Expense expense, IFormFile file, string contentType, CancellationToken cancellationToken = default)
    {
        if (!settings.IsEnabled
            || expense.Category != ExpenseCategory.Hotel
            || !string.Equals(contentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
            return null;

        var result = await ReceiptOcrFunction.PostAsync<HotelReceiptOcrResult>(
            httpClient, settings, settings.GetEndpoint(ReceiptOcrOptions.HotelReceiptPath), expense, file, contentType, logger, cancellationToken);
        return result is null ? null : Compare(expense, result);
    }

    /// <summary>
    /// Null when the expense date is within the stay (check-in to check-out, both included) and its
    /// amount is the receipt total. Otherwise reports the differences, with check-in as the receipt date.
    /// Values that could not be read (missing check-in, missing or zero total) never count as a difference;
    /// without a check-out after check-in, only the check-in date is accepted.
    /// </summary>
    internal static ReceiptOcrCheck? Compare(Expense expense, HotelReceiptOcrResult ocr)
    {
        var mismatches = new List<ReceiptOcrMismatch>();

        if (ocr.CheckIn is { } checkIn)
        {
            var lastDay = ocr.CheckOut is { } checkOut && checkOut > checkIn ? checkOut : checkIn;
            if (expense.Date < checkIn || expense.Date > lastDay)
            {
                mismatches.Add(new ReceiptOcrMismatch(
                    ReceiptOcrField.Date,
                    expense.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    checkIn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
            }
        }

        if (ocr.Total is { } total && total > 0 && Math.Abs(total - expense.Amount) >= 0.01m)
        {
            mismatches.Add(new ReceiptOcrMismatch(
                ReceiptOcrField.Amount,
                expense.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                total.ToString("0.00", CultureInfo.InvariantCulture)));
        }

        return mismatches.Count == 0 ? null : new ReceiptOcrCheck(mismatches);
    }

    /// <summary>Subset of the OCR function response (VoyageOcr HotelReceiptResult) used here.</summary>
    internal sealed record HotelReceiptOcrResult(DateOnly? CheckIn, DateOnly? CheckOut, decimal? Total, bool NeedsReview);
}
