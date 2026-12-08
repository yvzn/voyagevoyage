namespace VoyageOcr.Core.Ocr;

/// <summary>One recognised text line.</summary>
/// <param name="Text">Words joined by a single space.</param>
/// <param name="Height">Median word bounding-box height in pixels (proxy for font size).</param>
/// <param name="Confidence">Mean word confidence, 0-100.</param>
public sealed record OcrLine(string Text, int Height, float Confidence);

public sealed record OcrResult(IReadOnlyList<OcrLine> Lines, float MeanConfidence)
{
    public string Text => string.Join('\n', Lines.Select(l => l.Text));

    /// <summary>Builds a result from plain text, one line per row, all lines same height. Handy for tests.</summary>
    public static OcrResult FromText(string text, int height = 20) =>
        new(text.Split('\n').Select(l => new OcrLine(l.TrimEnd('\r'), height, 90f)).ToList(), 90f);
}
