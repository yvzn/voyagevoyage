namespace VoyageOcr.Core.Ocr;

/// <summary>Turns an image (PNG/JPG bytes) into text lines. Swappable (Tesseract today, RapidOCR later).</summary>
public interface IOcrEngine
{
    Task<OcrResult> RecognizeAsync(byte[] image, CancellationToken cancellationToken = default);
}
