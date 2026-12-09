namespace VoyageOcr.Core.Pdf;

/// <summary>A word of the PDF text layer. PDF coordinates: origin bottom-left, Y grows upwards.</summary>
public sealed record PdfWord(int Page, double Left, double Bottom, double Right, string Text);

/// <summary>Words of a PDF plus each page's width (used to tell the left and right columns apart).</summary>
public sealed record PdfText(IReadOnlyList<PdfWord> Words, IReadOnlyDictionary<int, double> PageWidths);
