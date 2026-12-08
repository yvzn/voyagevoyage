namespace VoyageVoyage.Server.Services;

/// <summary>
/// Settings for the optional meal receipt OCR function (section "Ocr" in appsettings.json).
/// OCR is disabled when <see cref="MealReceiptUrl"/> is empty.
/// </summary>
public sealed class MealReceiptOcrOptions
{
    public const string SectionName = "Ocr";

    /// <summary>Full URL of the OCR endpoint, e.g. http://localhost:7138/api/receipts/meal.</summary>
    public string MealReceiptUrl { get; set; } = string.Empty;

    /// <summary>Azure Functions key, sent as x-functions-key. Not needed locally.</summary>
    public string FunctionKey { get; set; } = string.Empty;

    /// <summary>
    /// Minimum OCR confidence (0..1) for a field to be compared with the expense.
    /// Kept high on purpose: a false alarm costs more user trust than a missed mismatch.
    /// </summary>
    public double ConfidenceThreshold { get; set; } = 0.8;

    /// <summary>The upload waits at most this long for the OCR; after that the check is skipped.</summary>
    public int TimeoutSeconds { get; set; } = 15;

    /// <summary>
    /// True only for an absolute http(s) URL, so a placeholder left by the deployment
    /// (e.g. an undefined pipeline variable "$(ocrMealReceiptUrl)") turns OCR off instead of failing uploads.
    /// </summary>
    public bool IsEnabled =>
        Uri.TryCreate(MealReceiptUrl, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
