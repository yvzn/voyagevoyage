using VoyageOcr.Core.HotelReceipts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace VoyageOcr.Functions;

/// <summary>
/// POST /api/receipts/hotel
/// Body: raw PDF bytes (Content-Type application/pdf), a hotel invoice or a booking site receipt (Expedia, Hotels.com...).
/// Query: ?debug=true adds the text lines read from the PDF to the response.
/// </summary>
public sealed class HotelReceiptFunction(HotelReceiptReader reader, ILogger<HotelReceiptFunction> logger)
{
    private const long MaxBytes = 10 * 1024 * 1024;

    [Function("HotelReceipt")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "receipts/hotel")] HttpRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ContentLength is > MaxBytes)
            return new ObjectResult(new { error = $"PDF larger than {MaxBytes / (1024 * 1024)} MB" }) { StatusCode = StatusCodes.Status413PayloadTooLarge };

        var contentType = request.ContentType?.Split(';')[0].Trim().ToLowerInvariant();
        if (contentType is not null and not ("application/pdf" or "application/octet-stream"))
            return new ObjectResult(new { error = "Content-Type must be application/pdf" }) { StatusCode = StatusCodes.Status415UnsupportedMediaType };

        using var buffer = new MemoryStream();
        await request.Body.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length == 0)
            return new BadRequestObjectResult(new { error = "Empty body: send the receipt PDF bytes" });
        if (buffer.Length > MaxBytes)
            return new ObjectResult(new { error = $"PDF larger than {MaxBytes / (1024 * 1024)} MB" }) { StatusCode = StatusCodes.Status413PayloadTooLarge };

        var debug = bool.TryParse(request.Query["debug"], out var d) && d;

        HotelReceiptResult result;
        try
        {
            result = reader.Read(buffer.ToArray(), debug);
        }
        catch (InvalidDataException ex)
        {
            logger.LogWarning(ex, "Unreadable PDF");
            return new BadRequestObjectResult(new { error = "Unreadable PDF" });
        }

        logger.LogInformation(
            "Hotel receipt read: checkIn={CheckIn} checkOut={CheckOut} total={Total} review={Review}",
            result.CheckIn, result.CheckOut, result.Total, result.NeedsReview);

        return new OkObjectResult(result);
    }
}
