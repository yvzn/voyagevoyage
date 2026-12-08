using VoyageOcr.Core.Ocr;

namespace VoyageOcr.Core.MealReceipts;

/// <summary>Image bytes -> OCR -> extraction.</summary>
public sealed class MealReceiptReader(IOcrEngine ocr, MealReceiptExtractor extractor)
{
    public async Task<MealReceiptResult> ReadAsync(byte[] image, bool includeDebug = false, CancellationToken cancellationToken = default)
    {
        var text = await ocr.RecognizeAsync(image, cancellationToken);
        return extractor.Extract(text, includeDebug);
    }
}
