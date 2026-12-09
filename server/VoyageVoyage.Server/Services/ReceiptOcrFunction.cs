using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

/// <summary>
/// Cross-checks a receipt against its saved expense using the optional OCR function.
/// One implementation per expense category; each returns null for receipts it does not handle.
/// </summary>
public interface IReceiptOcrCheckService
{
    /// <summary>
    /// Returns the differences between the expense and the receipt, or null when there is
    /// nothing to report: OCR disabled, other category, unsupported file type, OCR error or
    /// timeout, values not read reliably, or values match.
    /// Never throws for OCR problems: the check must not break the upload.
    /// </summary>
    Task<ReceiptOcrCheck?> CheckAsync(Expense expense, IFormFile file, string contentType, CancellationToken cancellationToken = default);
}

/// <summary>Calls an endpoint of the OCR function app with the receipt bytes.</summary>
internal static class ReceiptOcrFunction
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Posts the file to <paramref name="url"/> and reads the JSON response, or returns null
    /// (logged) on HTTP error, timeout or invalid JSON. Only throws when <paramref name="cancellationToken"/> is cancelled.
    /// </summary>
    public static async Task<T?> PostAsync<T>(
        HttpClient httpClient,
        ReceiptOcrOptions settings,
        Uri url,
        Expense expense,
        IFormFile file,
        string contentType,
        ILogger logger,
        CancellationToken cancellationToken) where T : class
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));

            await using var stream = file.OpenReadStream();
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StreamContent(stream),
            };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            if (!string.IsNullOrWhiteSpace(settings.FunctionKey))
                request.Headers.Add("x-functions-key", settings.FunctionKey);

            using var response = await httpClient.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("{Category} receipt OCR returned {StatusCode} for expense {ExpenseId}",
                    expense.Category, (int)response.StatusCode, expense.Id);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<T>(JsonOptions, timeout.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            if (cancellationToken.IsCancellationRequested)
                throw;
            logger.LogWarning(ex, "{Category} receipt OCR failed for expense {ExpenseId}; skipping the check",
                expense.Category, expense.Id);
            return null;
        }
    }
}
