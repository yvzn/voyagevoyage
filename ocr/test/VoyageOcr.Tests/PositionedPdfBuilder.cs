using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;

namespace VoyageOcr.Tests;

/// <summary>
/// Builds a one-page A4 PDF from text placed at given positions (PDF points, origin bottom-left), to reproduce the
/// layout of real documents with fake data. Several pieces of text at the same Y form one line.
/// </summary>
internal sealed class PositionedPdfBuilder
{
    private readonly List<(string Text, double X, double Y)> _texts = [];

    public PositionedPdfBuilder Text(double x, double y, string text)
    {
        _texts.Add((text, x, y));
        return this;
    }

    /// <summary>Label at x, value at valueX, on the same line.</summary>
    public PositionedPdfBuilder Row(double y, double x, string label, double valueX, string value) =>
        Text(x, y, label).Text(valueX, y, value);

    public byte[] Build()
    {
        var builder = new PdfDocumentBuilder();
        // TrueType font: the Standard 14 fonts have no "é", "û" or "€" glyph. Tests already need Windows (Tesseract).
        var fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var font = builder.AddTrueTypeFont(File.ReadAllBytes(Path.Combine(fonts, "arial.ttf")));
        var page = builder.AddPage(PageSize.A4);
        foreach (var (text, x, y) in _texts)
            page.AddText(text, 9, new PdfPoint(x, y), font);
        return builder.Build();
    }
}
