namespace VoyageOcr.Core.Pdf;

/// <summary>Words sharing a baseline, left to right.</summary>
public sealed record PdfLine(int Page, double Bottom, IReadOnlyList<PdfWord> Words)
{
    public string Text { get; } = string.Join(' ', Words.Select(w => w.Text));

    /// <summary>Reading order across pages: page first, then top to bottom.</summary>
    public double Order => Page * 100_000 - Bottom;

    /// <summary>Groups words into lines, in reading order. Words closer than <paramref name="tolerance"/> points vertically share a line.</summary>
    public static List<PdfLine> Group(IEnumerable<PdfWord> words, double tolerance)
    {
        var lines = new List<PdfLine>();
        foreach (var page in words.GroupBy(w => w.Page))
        {
            var current = new List<PdfWord>();
            foreach (var word in page.OrderByDescending(w => w.Bottom).ThenBy(w => w.Left))
            {
                if (current.Count > 0 && Math.Abs(current[0].Bottom - word.Bottom) > tolerance)
                {
                    lines.Add(ToLine(current));
                    current = [];
                }
                current.Add(word);
            }
            if (current.Count > 0) lines.Add(ToLine(current));
        }
        return lines.OrderBy(l => l.Order).ToList();

        static PdfLine ToLine(List<PdfWord> words) =>
            new(words[0].Page, words.Max(w => w.Bottom), words.OrderBy(w => w.Left).ToList());
    }
}
