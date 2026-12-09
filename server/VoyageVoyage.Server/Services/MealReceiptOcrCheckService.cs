using System.Globalization;
using Microsoft.Extensions.Options;
using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

/// <summary>
/// Cross-checks a meal receipt (PNG/JPEG) against its expense. Only fields read with at least
/// the user's OCR confidence threshold (TravelConstraints.OcrConfidenceThresholdPercent) are compared.
/// </summary>
public sealed class MealReceiptOcrCheckService(
    HttpClient httpClient,
    IOptions<ReceiptOcrOptions> options,
    ITravelConstraintsService travelConstraintsService,
    ILogger<MealReceiptOcrCheckService> logger) : IReceiptOcrCheckService
{
    private static readonly HashSet<string> SupportedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
    };

    private readonly ReceiptOcrOptions settings = options.Value;

    public async Task<ReceiptOcrCheck?> CheckAsync(Expense expense, IFormFile file, string contentType, CancellationToken cancellationToken = default)
    {
        if (!settings.IsEnabled || expense.Category != ExpenseCategory.Meal || !SupportedContentTypes.Contains(contentType))
            return null;

        var result = await ReceiptOcrFunction.PostAsync<MealReceiptOcrResult>(
            httpClient, settings, settings.GetEndpoint(ReceiptOcrOptions.MealReceiptPath), expense, file, contentType, logger, cancellationToken);
        if (result is null)
            return null;

        // Per-user setting (settings page); kept high by default because a false alarm
        // costs more user trust than a missed mismatch.
        var constraints = await travelConstraintsService.GetAsync();
        var thresholdPercent = constraints?.OcrConfidenceThresholdPercent ?? TravelConstraints.DefaultOcrConfidenceThresholdPercent;
        return Compare(expense, result, (double)thresholdPercent / 100);
    }

    internal static ReceiptOcrCheck? Compare(Expense expense, MealReceiptOcrResult ocr, double confidenceThreshold)
    {
        var mismatches = new List<ReceiptOcrMismatch>();

        if (ocr.Date is { } date && ocr.DateConfidence >= confidenceThreshold && date != expense.Date)
        {
            mismatches.Add(new ReceiptOcrMismatch(
                ReceiptOcrField.Date,
                expense.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
        }

        if (ocr.Amount is { } amount && ocr.AmountConfidence >= confidenceThreshold && Math.Abs(amount - expense.Amount) >= 0.01m)
        {
            mismatches.Add(new ReceiptOcrMismatch(
                ReceiptOcrField.Amount,
                expense.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                amount.ToString("0.00", CultureInfo.InvariantCulture)));
        }

        return mismatches.Count == 0 ? null : new ReceiptOcrCheck(mismatches);
    }

    /// <summary>Subset of the OCR function response (VoyageOcr MealReceiptResult) used here.</summary>
    internal sealed record MealReceiptOcrResult(
        DateOnly? Date,
        decimal? Amount,
        double DateConfidence,
        double AmountConfidence);
}
