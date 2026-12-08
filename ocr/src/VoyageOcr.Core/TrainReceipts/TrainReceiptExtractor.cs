using System.Globalization;
using System.Text.RegularExpressions;

namespace VoyageOcr.Core.TrainReceipts;

/// <summary>
/// Pure extraction logic for SNCF Connect "Justificatif d'achat" PDFs: positioned words in, journeys out.
/// <para>
/// Layout: the "Détail des achats" section lists one block per trip in the left column (stations header, then
/// "Aller dd/MM/yyyy à HH:mm:ss" and optional "Retour ..." legs). Prices sit in the right column, one per
/// booking reference, vertically inside the block of the trip they pay for. Amounts are therefore attributed by
/// position (which block they fall into), not by reading order.
/// </para>
/// </summary>
public sealed partial class TrainReceiptExtractor
{
    /// <summary>Words closer than this vertically (points) are on the same line.</summary>
    private const double LineTolerance = 1.5;

    /// <summary>Minimum gap (points) between the two station names in a block header (the arrow is not text).</summary>
    private const double MinStationGap = 6;

    public TrainReceiptResult Extract(PdfText pdf, bool includeDebug = false)
    {
        var warnings = new List<string>();
        var (all, left, right) = BuildLines(pdf);
        var debug = includeDebug
            ? new TrainReceiptDebug(all.Select(l => $"p{l.Page} y{l.Bottom:0} | {l.Text}").ToList())
            : null;

        if (pdf.Words.Count == 0)
        {
            warnings.Add("PDF has no text layer (scanned document?)");
            return new TrainReceiptResult { NeedsReview = true, Warnings = warnings, Debug = debug };
        }

        var total = FindTotal(all, warnings);
        var (start, end) = FindPurchaseSection(all, warnings);

        var blocks = FindBlocks(left.Where(l => l.Order > start && l.Order < end), warnings);
        AttachAmounts(blocks, right.Where(l => l.Order > start && l.Order < end), warnings);

        var journeys = blocks.SelectMany(b => b.Journeys).ToList();
        if (journeys.Count == 0) warnings.Add("No journey found");

        var amounts = journeys.Select(j => j.Amount).ToList();
        if (journeys.Count > 0 && total is not null && amounts.All(a => a is not null))
        {
            var sum = amounts.Sum(a => a!.Value);
            if (sum != total) warnings.Add($"Journey amounts ({sum}) do not add up to the total ({total})");
        }

        return new TrainReceiptResult
        {
            Total = total,
            Journeys = journeys,
            NeedsReview = warnings.Count > 0,
            Warnings = warnings,
            Debug = debug,
        };
    }

    // ---- lines -------------------------------------------------------------------------------------------

    private sealed record Line(int Page, double Bottom, IReadOnlyList<PdfWord> Words)
    {
        public string Text { get; } = string.Join(' ', Words.Select(w => w.Text));

        /// <summary>Reading order across pages: page first, then top to bottom.</summary>
        public double Order => Page * 100_000 - Bottom;
    }

    /// <summary>
    /// Groups words into lines: full-width lines (headings, totals) and the same words split into the left
    /// (journeys) and right (prices) halves of the page, so a price never merges into a journey line.
    /// </summary>
    private static (List<Line> All, List<Line> Left, List<Line> Right) BuildLines(PdfText pdf)
    {
        bool IsLeft(PdfWord w) => w.Left < (pdf.PageWidths.TryGetValue(w.Page, out var width) ? width : 595) / 2;

        return (Group(pdf.Words), Group(pdf.Words.Where(IsLeft)), Group(pdf.Words.Where(w => !IsLeft(w))));

        static List<Line> Group(IEnumerable<PdfWord> words)
        {
            var lines = new List<Line>();
            foreach (var page in words.GroupBy(w => w.Page))
            {
                var current = new List<PdfWord>();
                foreach (var word in page.OrderByDescending(w => w.Bottom).ThenBy(w => w.Left))
                {
                    if (current.Count > 0 && Math.Abs(current[0].Bottom - word.Bottom) > LineTolerance)
                    {
                        lines.Add(ToLine(current));
                        current = [];
                    }
                    current.Add(word);
                }
                if (current.Count > 0) lines.Add(ToLine(current));
            }
            return lines.OrderBy(l => l.Order).ToList();
        }

        static Line ToLine(List<PdfWord> words) =>
            new(words[0].Page, words.Max(w => w.Bottom), words.OrderBy(w => w.Left).ToList());
    }

    // ---- total and section ---------------------------------------------------------------------------------

    private static decimal? FindTotal(IEnumerable<Line> lines, List<string> warnings)
    {
        foreach (var line in lines)
        {
            var match = TotalRegex().Match(line.Text);
            if (match.Success) return ParseAmount(match.Groups["amount"].Value);
        }

        warnings.Add("No \"Montant total (TTC)\" found");
        return null;
    }

    /// <summary>Order range of "Détail des achats" (exclusive bounds). Whole document when the heading is missing.</summary>
    private static (double Start, double End) FindPurchaseSection(List<Line> ordered, List<string> warnings)
    {
        var startLine = ordered.FirstOrDefault(l => PurchaseHeadingRegex().IsMatch(l.Text));
        if (startLine is null)
        {
            warnings.Add("No \"Détail des achats\" section found, reading the whole document");
            return (double.MinValue, double.MaxValue);
        }

        var endLine = ordered.FirstOrDefault(l => l.Order > startLine.Order && SectionEndRegex().IsMatch(l.Text));
        return (startLine.Order, endLine?.Order ?? double.MaxValue);
    }

    // ---- journeys ------------------------------------------------------------------------------------------

    private sealed class Block(Line header, double start)
    {
        public Line Header { get; } = header;

        /// <summary>Order of the block's first line: amounts at or below this belong to it (until the next block).</summary>
        public double Start { get; } = start;

        public List<TrainJourney> Journeys { get; } = [];
        public List<decimal> Amounts { get; } = [];
    }

    /// <summary>
    /// A block starts at a station header: the first digit-free, non "Voyageur" line after the previous leg
    /// (preferring one whose words show the gap left by the arrow). Legs then attach to the current block.
    /// </summary>
    private static List<Block> FindBlocks(IEnumerable<Line> lines, List<string> warnings)
    {
        var blocks = new List<Block>();
        var candidates = new List<Line>();
        string? from = null, to = null;

        foreach (var line in lines)
        {
            var leg = LegRegex().Match(line.Text);
            if (!leg.Success)
            {
                if (!line.Text.Any(char.IsDigit) && !line.Text.StartsWith("Voyageur", StringComparison.OrdinalIgnoreCase))
                    candidates.Add(line);
                continue;
            }

            if (candidates.Count > 0)
            {
                var header = candidates.FirstOrDefault(c => SplitStations(c) is (not null, not null)) ?? candidates[0];
                (from, to) = SplitStations(header);
                if (to is null) warnings.Add($"Could not split stations in \"{header.Text}\"");
                blocks.Add(new Block(header, header.Order));
                candidates.Clear();
            }
            else if (blocks.Count == 0)
            {
                warnings.Add($"No stations found before \"{line.Text}\"");
                blocks.Add(new Block(line, line.Order));
            }

            var block = blocks[^1];
            if (!TryParseDateTime(leg, out var when))
            {
                warnings.Add($"Invalid date in \"{line.Text}\"");
                continue;
            }

            var isReturn = leg.Groups["kind"].Value.StartsWith('R');
            var last = block.Journeys.Count > 0 ? block.Journeys[^1] : null;
            if (isReturn && last is { Return: null } && when > last.Departure)
            {
                block.Journeys[^1] = last with { Return = when };
            }
            else
            {
                if (isReturn) warnings.Add($"Return leg without outbound leg: \"{line.Text}\"");
                block.Journeys.Add(new TrainJourney(from, to, when, null, null));
            }
        }

        return blocks;
    }

    /// <summary>Splits "Nantes  Paris Montparnasse" at the widest gap between words (or an explicit arrow).</summary>
    private static (string? From, string? To) SplitStations(Line header)
    {
        var words = header.Words;
        var arrow = words.ToList().FindIndex(w => w.Text is "→" or "->" or ">" or "›" or "-");
        if (arrow > 0 && arrow < words.Count - 1)
            return (Join(words.Take(arrow)), Join(words.Skip(arrow + 1)));

        if (words.Count < 2) return (header.Text, null);

        var gaps = Enumerable.Range(1, words.Count - 1).Select(i => (Index: i, Gap: words[i].Left - words[i - 1].Right)).ToList();
        var widest = gaps.MaxBy(g => g.Gap);
        var others = gaps.Where(g => g.Index != widest.Index).Select(g => g.Gap).DefaultIfEmpty(0).Max();
        if (widest.Gap < MinStationGap || widest.Gap < 2 * others) return (header.Text, null);

        return (Join(words.Take(widest.Index)), Join(words.Skip(widest.Index)));

        static string Join(IEnumerable<PdfWord> ws) => string.Join(' ', ws.Select(w => w.Text));
    }

    // ---- amounts -------------------------------------------------------------------------------------------

    /// <summary>
    /// Each right-column price belongs to the block it vertically falls into. One journey in the block: prices
    /// add up (e.g. outbound and return booked under two references). Several journeys: one price each, in order.
    /// </summary>
    private static void AttachAmounts(List<Block> blocks, IEnumerable<Line> right, List<string> warnings)
    {
        foreach (var line in right)
        {
            var match = AmountLineRegex().Match(line.Text);
            if (!match.Success) continue;

            var amount = ParseAmount(match.Groups["amount"].Value);
            var block = blocks.LastOrDefault(b => b.Start <= line.Order);
            if (block is null)
            {
                warnings.Add($"Amount {amount} found above the first journey, ignored");
                continue;
            }
            block.Amounts.Add(amount);
        }

        foreach (var block in blocks)
        {
            var journeys = block.Journeys;
            if (journeys.Count == 0) continue;

            if (block.Amounts.Count == 0)
            {
                warnings.Add($"No amount found for \"{block.Header.Text}\"");
            }
            else if (journeys.Count == 1)
            {
                journeys[0] = journeys[0] with { Amount = block.Amounts.Sum() };
            }
            else if (journeys.Count == block.Amounts.Count)
            {
                for (var i = 0; i < journeys.Count; i++) journeys[i] = journeys[i] with { Amount = block.Amounts[i] };
            }
            else
            {
                warnings.Add($"{block.Amounts.Count} amount(s) for {journeys.Count} journeys in \"{block.Header.Text}\": cannot attribute them");
            }
        }
    }

    // ---- parsing -------------------------------------------------------------------------------------------

    private static bool TryParseDateTime(Match leg, out DateTime value)
    {
        var text = $"{leg.Groups["date"].Value} {leg.Groups["h"].Value.PadLeft(2, '0')}:{leg.Groups["m"].Value}";
        return DateTime.TryParseExact(text, "dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
    }

    private static decimal ParseAmount(string text)
    {
        var cleaned = AmountNoiseRegex().Replace(text, "").Replace(',', '.');
        return decimal.Parse(cleaned, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
    }

    private const string Amount = @"(?<amount>\d{1,3}(?:[\s  .]\d{3})*,\d{2})";

    [GeneratedRegex(@"Montant\s+total\s*\(TTC\)\s*:?\s*" + Amount, RegexOptions.IgnoreCase)]
    private static partial Regex TotalRegex();

    [GeneratedRegex(@"^\s*" + Amount + @"\s*€?\s*$")]
    private static partial Regex AmountLineRegex();

    [GeneratedRegex(@"[\s  .]")]
    private static partial Regex AmountNoiseRegex();

    [GeneratedRegex(@"^(?<kind>Aller|Retour)\s+(?:le\s+)?(?<date>\d{2}/\d{2}/\d{4})\s+(?:à\s+)?(?<h>\d{1,2})[:h](?<m>\d{2})", RegexOptions.IgnoreCase)]
    private static partial Regex LegRegex();

    [GeneratedRegex(@"^D[ée]tail\s+des\s+achats", RegexOptions.IgnoreCase)]
    private static partial Regex PurchaseHeadingRegex();

    [GeneratedRegex(@"^(D[ée]tail\s+des\s+transactions|Tous\s+les\s+prix|Date\s+de\s+transaction)", RegexOptions.IgnoreCase)]
    private static partial Regex SectionEndRegex();
}
