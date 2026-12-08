using System.Globalization;
using System.Text.RegularExpressions;

namespace VoyageOcr.Core.MealReceipts;

/// <summary>Finds and scores receipt date candidates.</summary>
internal static partial class DateFinder
{
    private static readonly (string Prefix, int Month)[] FrenchMonths =
    [
        ("JANV", 1), ("FEV", 2), ("MARS", 3), ("AVR", 4), ("MAI", 5), ("JUIN", 6),
        ("JUIL", 7), ("AOU", 8), ("SEPT", 9), ("OCT", 10), ("NOV", 11), ("DEC", 12),
    ];

    public static IReadOnlyList<DateCandidate> Find(IReadOnlyList<string> lines, DateOnly today, int maxAgeDays, List<string> warnings)
    {
        var minDate = today.AddDays(-maxAgeDays);
        var maxDate = today.AddDays(1); // tolerate timezone skew
        var hits = new List<(DateOnly Value, int Score, string Line)>();

        foreach (var line in lines)
        {
            var upper = TextNormalizer.ForKeywords(line);
            var lineBonus = 0;
            if (TimePattern().IsMatch(line)) lineBonus += 2;          // "17/09/2026 12:19:48"
            if (DateKeyword().IsMatch(upper)) lineBonus += 1;          // "Date : ..."

            foreach (var date in Parse(line, upper))
            {
                // Future dates are almost always OCR misreads ("2076"): drop them.
                if (date > maxDate)
                {
                    warnings.Add($"Ignored future date {date:yyyy-MM-dd} in \"{line}\"");
                    continue;
                }
                hits.Add((date, 1 + lineBonus, line));
            }
        }

        return hits
            .GroupBy(h => h.Value)
            .Select(g =>
            {
                var best = g.MaxBy(h => h.Score);
                // Repeated date adds weight (receipts often print it at top and bottom).
                // Old dates are kept (they may be real) but marked, and ranked after recent ones.
                return new DateCandidate(g.Key, best.Score + (g.Count() - 1), g.Count(), best.Line, TooOld: g.Key < minDate);
            })
            .OrderBy(c => c.TooOld)
            .ThenByDescending(c => c.Score)
            .ThenByDescending(c => c.Value)
            .ToList();
    }

    private static IEnumerable<DateOnly> Parse(string line, string upper)
    {
        foreach (Match m in NumericDate().Matches(line))
        {
            var year = int.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture);
            if (year < 100) year += 2000;
            if (TryCreate(year, m.Groups["m"].Value, m.Groups["d"].Value, out var d)) yield return d;
        }

        foreach (Match m in IsoDate().Matches(line))
            if (TryCreate(int.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture), m.Groups["m"].Value, m.Groups["d"].Value, out var d))
                yield return d;

        foreach (Match m in TextDate().Matches(upper))
        {
            var name = m.Groups["mon"].Value;
            var month = FrenchMonths.FirstOrDefault(fm => name.StartsWith(fm.Prefix, StringComparison.Ordinal)).Month;
            if (month == 0) continue;
            if (TryCreate(int.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture), month.ToString(CultureInfo.InvariantCulture), m.Groups["d"].Value, out var d))
                yield return d;
        }
    }

    private static bool TryCreate(int year, string month, string day, out DateOnly date)
    {
        date = default;
        var m = int.Parse(month, CultureInfo.InvariantCulture);
        var d = int.Parse(day, CultureInfo.InvariantCulture);
        if (m is < 1 or > 12 || d < 1 || d > DateTime.DaysInMonth(Math.Clamp(year, 1, 9999), m)) return false;
        date = new DateOnly(year, m, d);
        return true;
    }

    // dd/MM/yyyy, dd.MM.yy, dd-MM-yyyy (French order)
    [GeneratedRegex(@"(?<![\d/.\-])(?<d>\d{1,2})\s?[/.\-]\s?(?<m>\d{1,2})\s?[/.\-]\s?(?<y>\d{4}|\d{2})(?![\d/.\-]?\d)")]
    private static partial Regex NumericDate();

    [GeneratedRegex(@"(?<!\d)(?<y>20\d{2})-(?<m>\d{2})-(?<d>\d{2})(?!\d)")]
    private static partial Regex IsoDate();

    // "17 sept. 2026", "17 SEPTEMBRE 2026" (matched on upper-case, accent-free text)
    [GeneratedRegex(@"(?<!\d)(?<d>\d{1,2})\s*(?<mon>JANV\w*|FEV\w*|MARS|AVR\w*|MAI|JUIN|JUIL\w*|AOU\w*|SEPT\w*|OCT\w*|NOV\w*|DEC\w*)\.?\s*(?<y>20\d{2})(?!\d)")]
    private static partial Regex TextDate();

    [GeneratedRegex(@"(?<!\d)\d{1,2}[:h]\d{2}(?!\d)")]
    private static partial Regex TimePattern();

    [GeneratedRegex(@"\bDATE\b|\bLE\s+\d")]
    private static partial Regex DateKeyword();
}
