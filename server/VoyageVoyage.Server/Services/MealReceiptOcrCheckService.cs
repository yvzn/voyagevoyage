using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

/// <summary>
/// Cross-checks a meal receipt against its saved expense using the optional OCR function.
/// </summary>
public interface IMealReceiptOcrCheckService
{
    /// <summary>
    /// Returns the differences between the expense and the receipt for fields read with at
    /// least the user's OCR confidence threshold (TravelConstraints.OcrConfidenceThresholdPercent),
    /// or null when there is nothing to report: OCR disabled, not a meal, unsupported file
    /// type (only PNG/JPEG), OCR error or timeout, low confidence, or values match.
    /// Never throws for OCR problems: the check must not break the upload.
    /// </summary>
    Task<ReceiptOcrCheck?> CheckAsync(Expense expense, IFormFile file, string contentType, CancellationToken cancellationToken = default);
}

public sealed class MealReceiptOcrCheckService(
    HttpClient httpClient,
    IOptions<MealReceiptOcrOptions> options,
    ITravelConstraintsService travelConstraintsService,
    ILogger<MealReceiptOcrCheckService> logger) : IMealReceiptOcrCheckService
{
    private static readonly HashSet<string> SupportedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
    };

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly MealReceiptOcrOptions settings = options.Value;

    public async Task<ReceiptOcrCheck?> CheckAsync(Expense expense, IFormFile file, string contentType, CancellationToken cancellationToken = default)
    {
        if (!settings.IsEnabled || expense.Category != ExpenseCategory.Meal || !SupportedContentTypes.Contains(contentType))
            return null;

        MealReceiptOcrResult? result;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));

            await using var stream = file.OpenReadStream();
            using var request = new HttpRequestMessage(HttpMethod.Post, settings.MealReceiptUrl)
            {
                Content = new StreamContent(stream),
            };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            if (!string.IsNullOrWhiteSpace(settings.FunctionKey))
                request.Headers.Add("x-functions-key", settings.FunctionKey);

            using var response = await httpClient.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Meal receipt OCR returned {StatusCode} for expense {ExpenseId}", (int)response.StatusCode, expense.Id);
                return null;
            }

            result = await response.Content.ReadFromJsonAsync<MealReceiptOcrResult>(JsonOptions, timeout.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            if (cancellationToken.IsCancellationRequested)
                throw;
            logger.LogWarning(ex, "Meal receipt OCR failed for expense {ExpenseId}; skipping the check", expense.Id);
            return null;
        }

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
