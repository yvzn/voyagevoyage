namespace VoyageOcr.Core.Ocr;

/// <remarks>
/// Defaults tuned on the flatbed-scanned samples in test/samples: plain grayscale at native resolution
/// (Tesseract's internal Otsu thresholding) beat upscaling and Sauvola binarisation on both receipts.
/// The knobs stay available for other scanners / phone photos.
/// </remarks>
public sealed class TesseractOcrOptions
{
    /// <summary>Folder containing <c>{Language}.traineddata</c>. Defaults to <c>{AppContext.BaseDirectory}/tessdata</c>.</summary>
    public string TessdataPath { get; set; } = Path.Combine(AppContext.BaseDirectory, "tessdata");

    public string Language { get; set; } = "fra";

    /// <summary>Images narrower than this are upscaled. 0 = never upscale.</summary>
    public int TargetWidth { get; set; }

    /// <summary>Upscale cap, to avoid blowing up tiny images.</summary>
    public float MaxScale { get; set; } = 3f;

    /// <summary>Apply Sauvola local binarisation before OCR (may help uneven lighting, e.g. phone photos).</summary>
    public bool Binarize { get; set; }

    /// <summary>Deskew (only applied after binarisation).</summary>
    public bool Deskew { get; set; }
}
