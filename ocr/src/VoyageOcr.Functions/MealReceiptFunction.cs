using VoyageOcr.Core.MealReceipts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace VoyageOcr.Functions;

/// <summary>
/// POST /api/receipts/meal
/// Body: raw PNG or JPEG bytes (Content-Type image/png or image/jpeg).
/// Query: ?debug=true adds OCR text and scored candidates to the response.
/// </summary>
public sealed class MealReceiptFunction(MealReceiptReader reader, ILogger<MealReceiptFunction> logger)
{
    private const long MaxBytes = 10 * 1024 * 1024;

    [Function("MealReceipt")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "receipts/meal")] HttpRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ContentLength is > MaxBytes)
            return new ObjectResult(new { error = $"Image larger than {MaxBytes / (1024 * 1024)} MB" }) { StatusCode = StatusCodes.Status413PayloadTooLarge };

        var contentType = request.ContentType?.Split(';')[0].Trim().ToLowerInvariant();
        if (contentType is not null and not ("image/png" or "image/jpeg" or "image/jpg" or "application/octet-stream"))
            return new ObjectResult(new { error = "Content-Type must be image/png or image/jpeg" }) { StatusCode = StatusCodes.Status415UnsupportedMediaType };

        using var buffer = new MemoryStream();
        await request.Body.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length == 0)
            return new BadRequestObjectResult(new { error = "Empty body: send the receipt image bytes" });
        if (buffer.Length > MaxBytes)
            return new ObjectResult(new { error = $"Image larger than {MaxBytes / (1024 * 1024)} MB" }) { StatusCode = StatusCodes.Status413PayloadTooLarge };

        var debug = bool.TryParse(request.Query["debug"], out var d) && d;

        MealReceiptResult result;
        try
        {
            result = await reader.ReadAsync(buffer.ToArray(), debug, cancellationToken);
        }
        catch (IOException ex)
        {
            // Leptonica could not decode the bytes.
            logger.LogWarning(ex, "Unreadable image");
            return new BadRequestObjectResult(new { error = "Unreadable image (expected PNG or JPEG)" });
        }

        logger.LogInformation(
            "Meal receipt read: date={Date} amount={Amount} dateConf={DateConf} amountConf={AmountConf} review={Review}",
            result.Date, result.Amount, result.DateConfidence, result.AmountConfidence, result.NeedsReview);

        return new OkObjectResult(result);
    }
}
