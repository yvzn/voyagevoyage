using System.Globalization;
using System.Text.RegularExpressions;
using VoyageOcr.Core.Ocr;

namespace VoyageOcr.Core.MealReceipts;

/// <summary>Finds and scores "total including VAT" candidates.</summary>
internal static partial class AmountFinder
{
    private sealed record Rule(Regex Pattern, int Score, string Reason);

    // Evaluated on upper-case, accent-free text. First matching rule of each group wins.
    private static readonly Rule[] TotalRules =
    [
        // TOTA[LI1|]: OCR often reads the final L as i/I/1 ("Totai TTC"); T[TI]C: "TIC".
        new(new(@"\bTOTA[LI1|]\s*T\.?[TI]\.?C\b", RegexOptions.Compiled), 6, "TOTAL TTC"),
        new(new(@"\bNET\s*A\s*PAYER\b|\bA\s*PAYER\b|\bMONTANT\s*DU\b", RegexOptions.Compiled), 5, "A PAYER"),
        new(new(@"\bTOTA[LI1|]\b", RegexOptions.Compiled), 3, "TOTAL"),
        new(new(@"\bT\.?[TI]\.?C\b", RegexOptions.Compiled), 2, "TTC"),
        new(new(@"\bMONTANT\b", RegexOptions.Compiled), 1, "MONTANT"),
    ];

    private static readonly Rule[] PaymentRules =
    [
        new(new(@"\b(CB|CARTE|VISA|MASTERCARD|AMEX|PAIEMENT|PAYE|REGLEMENT|SANS\s*CONTACT)\b", RegexOptions.Compiled), 2, "payment"),
    ];

    private static readonly Rule[] NegativeRules =
    [
        new(new(@"\bRENDU\b|\bMONNAIE\b", RegexOptions.Compiled), -6, "change given"),
        new(new(@"\bHT\b|HORS\s*TAXES?", RegexOptions.Compiled), -5, "HT"),
        new(new(@"SOUS[\s\-]*TOTAL", RegexOptions.Compiled), -4, "sub-total"),
        new(new(@"\bT\.?V\.?A(?=\b|\d)", RegexOptions.Compiled), -3, "VAT line"),   // also "TVA20%"
        new(new(@"\b(TEL|FAX|SIRET|SIREN|RCS|VERSION|TABLE|TICKET|CAISSE)\b", RegexOptions.Compiled), -3, "metadata line"),
        new(new(@"\bREMISE\b|\bREDUC", RegexOptions.Compiled), -3, "discount"),
        new(new(@"\bPOURBOIRE\b|\bTIP\b", RegexOptions.Compiled), -2, "tip"),
        new(new(@"\bESPECES\b", RegexOptions.Compiled), -1, "cash tendered"),
    ];

    public static IReadOnlyList<AmountCandidate> Find(IReadOnlyList<OcrLine> lines, IReadOnlyList<string> normalized)
    {
        var medianHeight = MedianHeight(lines);
        var hits = new List<(decimal Value, int Score, string Line, int LineIndex, List<string> Reasons)>();
        var vatConfirmed = new HashSet<decimal>();
        var itemLines = new List<(int Line, decimal Value)>(); // rightmost amount of plain article lines

        for (var i = 0; i < lines.Count; i++)
        {
            var text = normalized[i];
            var amounts = Amounts(text);
            if (amounts.Count == 0) continue;

            // VAT table row "HT  TVA  TTC": HT + TVA = TTC confirms the total.
            if (amounts.Count >= 3)
                foreach (var c in amounts)
                    if (amounts.Any(a => a != c && amounts.Any(b => b != c && a + b == c)))
                        vatConfirmed.Add(c);

            var upper = TextNormalizer.ForKeywords(text);
            var lineScore = 0;
            var reasons = new List<string>();
            Apply(TotalRules, upper, ref lineScore, reasons, firstOnly: true);
            Apply(PaymentRules, upper, ref lineScore, reasons, firstOnly: true);
            Apply(NegativeRules, upper, ref lineScore, reasons, firstOnly: false);

            // Article lines (no total / VAT / metadata keyword; discounts allowed) feed the items-sum check.
            if (reasons.Count == 0 || reasons is ["discount"])
                itemLines.Add((i, amounts[^1]));
            else
                itemLines.Add((i, decimal.MinValue)); // breaks contiguous runs

            if (medianHeight > 0 && lines[i].Height > 0)
            {
                var ratio = (double)lines[i].Height / medianHeight;
                if (ratio >= 1.35) { lineScore += 3; reasons.Add($"large font x{ratio:0.00}"); }
                else if (ratio >= 1.15) { lineScore += 1; reasons.Add($"larger font x{ratio:0.00}"); }
            }

            foreach (var a in amounts)
                hits.Add((a, lineScore, lines[i].Text, i, reasons));
        }

        var itemSums = ItemSums(itemLines);

        return hits
            .GroupBy(h => h.Value)
            .Select(g =>
            {
                var best = g.MaxBy(h => h.Score);
                var reasons = new List<string>(best.Reasons);
                var score = best.Score;
                var count = g.Count();
                if (count > 1) { var bonus = Math.Min(count - 1, 2); score += bonus; reasons.Add($"seen {count}x"); }
                if (vatConfirmed.Contains(g.Key)) { score += 4; reasons.Add("HT + TVA = TTC"); }
                if (itemSums.TryGetValue(g.Key, out var lastItemLine) && g.Any(h => h.LineIndex > lastItemLine))
                {
                    score += 4; reasons.Add("sum of items");
                }
                return new AmountCandidate(g.Key, score, count, best.Line, reasons);
            })
            .Where(c => c.Value > 0)
            .OrderByDescending(c => c.Score)
            .ThenByDescending(c => c.Value)
            .ToList();
    }

    /// <summary>
    /// Sums of every run of 2+ consecutive article lines -> index of the run's last line.
    /// A total equal to such a sum and printed below it is very likely the real total.
    /// </summary>
    private static Dictionary<decimal, int> ItemSums(List<(int Line, decimal Value)> itemLines)
    {
        var sums = new Dictionary<decimal, int>();
        for (var start = 0; start < itemLines.Count; start++)
        {
            if (itemLines[start].Value == decimal.MinValue) continue;
            var sum = itemLines[start].Value;
            for (var end = start + 1; end < itemLines.Count && itemLines[end].Value != decimal.MinValue; end++)
            {
                sum += itemLines[end].Value;
                if (sum > 0) sums.TryAdd(sum, itemLines[end].Line);
            }
        }
        return sums;
    }

    public static bool IsVatConfirmed(AmountCandidate c) => c.Reasons.Contains("HT + TVA = TTC");

    private static List<decimal> Amounts(string text)
    {
        var list = new List<decimal>();
        foreach (Match m in AmountPattern().Matches(text))
        {
            var raw = (m.Groups["sign"].Success ? "-" : "") + m.Groups["int"].Value + "." + m.Groups["dec"].Value;
            list.Add(decimal.Parse(raw, CultureInfo.InvariantCulture));
        }
        return list;
    }

    private static void Apply(Rule[] rules, string upper, ref int score, List<string> reasons, bool firstOnly)
    {
        foreach (var r in rules)
        {
            if (!r.Pattern.IsMatch(upper)) continue;
            score += r.Score;
            reasons.Add(r.Reason);
            if (firstOnly) return;
        }
    }

    private static int MedianHeight(IReadOnlyList<OcrLine> lines)
    {
        var heights = lines.Where(l => l.Height > 0).Select(l => l.Height).Order().ToArray();
        return heights.Length == 0 ? 0 : heights[heights.Length / 2];
    }

    // 15,00 / 15.00 / 15,00€ / -1,46 — exactly two decimals, not part of a date, not a percentage.
    [GeneratedRegex(@"(?<![\d,./:])(?<sign>-\s?)?(?<int>\d{1,5})[,.](?<dec>\d{2})(?![\d%]|\s*%|[.,/]\d)")]
    private static partial Regex AmountPattern();
}
