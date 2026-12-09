namespace VoyageVoyage.Server.Services;

/// <summary>
/// Settings for the optional OCR function app (section "Ocr" in appsettings.json).
/// Every OCR check is disabled when <see cref="BaseUrl"/> is empty.
/// </summary>
public sealed class ReceiptOcrOptions
{
    public const string SectionName = "Ocr";

    /// <summary>Meal receipt endpoint, relative to <see cref="BaseUrl"/>.</summary>
    public const string MealReceiptPath = "receipts/meal";

    /// <summary>Train receipt endpoint, relative to <see cref="BaseUrl"/>.</summary>
    public const string TrainReceiptPath = "receipts/train";

    /// <summary>Hotel receipt / invoice endpoint, relative to <see cref="BaseUrl"/>.</summary>
    public const string HotelReceiptPath = "receipts/hotel";

    /// <summary>Base URL of the OCR function app's API, e.g. http://localhost:7138/api.</summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>Azure Functions key, sent as x-functions-key. Not needed locally.</summary>
    public string FunctionKey { get; set; } = string.Empty;

    /// <summary>The upload waits at most this long for the OCR; after that the check is skipped.</summary>
    public int TimeoutSeconds { get; set; } = 15;

    /// <summary>
    /// True only for an absolute http(s) URL, so a placeholder left by the deployment
    /// (e.g. an undefined pipeline variable "$(ocrBaseUrl)") turns OCR off instead of failing uploads.
    /// </summary>
    public bool IsEnabled => TryGetBaseUri(out _);

    /// <summary>Absolute URL of an endpoint, e.g. <see cref="MealReceiptPath"/>. Only valid when <see cref="IsEnabled"/>.</summary>
    public Uri GetEndpoint(string path) =>
        TryGetBaseUri(out var baseUri)
            ? new Uri(baseUri, path)
            : throw new InvalidOperationException("Ocr:BaseUrl is not an absolute http(s) URL.");

    private bool TryGetBaseUri(out Uri baseUri)
    {
        // Trailing slash so that "receipts/meal" is appended to ".../api" instead of replacing "api".
        var ok = Uri.TryCreate(BaseUrl.TrimEnd('/') + "/", UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        baseUri = ok ? uri! : null!;
        return ok;
    }
}
