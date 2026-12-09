using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using VoyageOcr.Core.Pdf;

namespace VoyageOcr.Core.HotelReceipts;

/// <summary>
/// Pure extraction logic for hotel invoices and booking receipts (PDF text layer): lines in, stay dates and total out.
/// <para>
/// Layouts vary by hotel software and booking site, so the rules are label driven rather than per template:
/// <list type="bullet">
/// <item>Dates: an arrival / departure label followed by a date ("Date d'arrivée : 24 août 2026", "Arrivée : 04/05/2026",
/// "Date of arrival : 29-10-26"), else a stay range ("Du 18/06/2026 au 19/06/2026", "15/10/2026 - 16/10/2026").</item>
/// <item>Total: the rightmost positive amount after the most specific total label found ("Montant Total T.T.C.",
/// "Total TTC", then a line starting with "Total"). Labels and amounts are matched on the same line by position, so a
/// two-column layout (labels left, amounts right) reads correctly.</item>
/// </list>
/// </para>
/// </summary>
public sealed partial class HotelReceiptExtractor
{
    /// <summary>Words closer than this vertically (points) are on the same line.</summary>
    private const double LineTolerance = 2.0;

    /// <summary>Longer stays are probably a misread date.</summary>
    private const int MaxNights = 31;

    public HotelReceiptResult Extract(PdfText pdf, bool includeDebug = false)
    {
        var warnings = new List<string>();
        var lines = PdfLine.Group(pdf.Words, LineTolerance);
        var debug = includeDebug
            ? new HotelReceiptDebug(lines.Select(l => $"p{l.Page} y{l.Bottom:0} | {l.Text}").ToList())
            : null;

        if (pdf.Words.Count == 0)
        {
            warnings.Add("PDF has no text layer (scanned document?)");
            return new HotelReceiptResult { NeedsReview = true, Warnings = warnings, Debug = debug };
        }

        var texts = lines.Select(l => Fold(l.Text)).ToList();
        var (checkIn, checkOut) = FindStay(texts, warnings);
        var total = FindTotal(texts, warnings);

        return new HotelReceiptResult
        {
            CheckIn = checkIn,
            CheckOut = checkOut,
            Total = total,
            NeedsReview = warnings.Count > 0,
            Warnings = warnings,
            Debug = debug,
        };
    }

    // ---- dates ---------------------------------------------------------------------------------------------

    private static (DateOnly? CheckIn, DateOnly? CheckOut) FindStay(List<string> texts, List<string> warnings)
    {
        var checkIn = FirstDate(texts, ArrivalRegex, "a");
        var checkOut = FirstDate(texts, DepartureRegex, "a");

        if (checkIn is null || checkOut is null)
        {
            var range = FirstRange(texts, FromToRegex) ?? FirstRange(texts, DashRangeRegex);
            if (range is var (from, to))
            {
                checkIn ??= from;
                checkOut ??= to;
            }
        }

        if (checkIn is null) warnings.Add("No check-in date found");
        if (checkOut is null) warnings.Add("No check-out date found");
        if (checkIn is { } i && checkOut is { } o)
        {
            var nights = o.DayNumber - i.DayNumber;
            if (nights <= 0) warnings.Add($"Check-out ({o:yyyy-MM-dd}) is not after check-in ({i:yyyy-MM-dd})");
            else if (nights > MaxNights) warnings.Add($"Unusually long stay: {nights} nights");
        }

        return (checkIn, checkOut);
    }

    private static DateOnly? FirstDate(IEnumerable<string> texts, Regex regex, string prefix)
    {
        foreach (var text in texts)
            foreach (Match match in regex.Matches(text))
                if (TryParseDate(match, prefix, out var date))
                    return date;
        return null;
    }

    /// <summary>First "from - to" pair where both dates parse and the second is not before the first.</summary>
    private static (DateOnly From, DateOnly To)? FirstRange(IEnumerable<string> texts, Regex regex)
    {
        foreach (var text in texts)
            foreach (Match match in regex.Matches(text))
                if (TryParseDate(match, "a", out var from) && TryParseDate(match, "b", out var to) && to > from)
                    return (from, to);
        return null;
    }

    private static bool TryParseDate(Match match, string prefix, out DateOnly date)
    {
        date = default;
        var d = match.Groups[prefix + "d"].Value;
        var m = match.Groups[prefix + "m"].Value;
        var monthName = match.Groups[prefix + "mn"].Value;
        var y = match.Groups[prefix + "y"].Value;

        var month = monthName.Length > 0 ? MonthFromName(monthName) : int.TryParse(m, out var mm) ? mm : 0;
        if (!int.TryParse(d, out var day) || !int.TryParse(y, out var year) || month is < 1 or > 12) return false;
        if (y.Length == 2) year += 2000;
        if (day < 1 || day > DateTime.DaysInMonth(year, month)) return false;

        date = new DateOnly(year, month, day);
        return true;
    }

    private static int MonthFromName(string name) => name switch
    {
        "janv" or "jan" => 1,
        "fevr" or "feb" => 2,
        "mars" or "mar" => 3,
        "avr" or "apr" => 4,
        "mai" or "may" => 5,
        "juin" or "jun" => 6,
        "juil" or "jul" => 7,
        "aout" or "aug" => 8,
        "sept" or "sep" => 9,
        "oct" => 10,
        "nov" => 11,
        "dec" => 12,
        _ => 0,
    };

    // ---- total ---------------------------------------------------------------------------------------------

    /// <summary>Most specific label first: the first label (over the whole document) followed by an amount wins.</summary>
    private static decimal? FindTotal(List<string> texts, List<string> warnings)
    {
        foreach (var label in TotalLabels)
        {
            foreach (var text in texts)
            {
                var match = label.Match(text);
                if (!match.Success) continue;

                var amount = AmountRegex().Matches(text[(match.Index + match.Length)..])
                    .Where(a => !a.Groups["sign"].Success)
                    .Select(a => (decimal?)ParseAmount(a))
                    .LastOrDefault();
                if (amount is null) continue;

                if (amount == 0) warnings.Add("Total is 0");
                return amount;
            }
        }

        warnings.Add("No total found");
        return null;
    }

    private static decimal ParseAmount(Match match)
    {
        var integer = match.Groups["int"].Value.Replace(" ", "");
        return decimal.Parse($"{integer}.{match.Groups["dec"].Value}", CultureInfo.InvariantCulture);
    }

    // ---- text ----------------------------------------------------------------------------------------------

    /// <summary>Lower-case, accent-free, with typographic apostrophes, dashes, minus signs and spaces made plain.</summary>
    internal static string Fold(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(c switch
            {
                '’' or '‘' or '`' => '\'',
                '−' or '–' or '—' or '‐' => '-',
                ' ' or ' ' or ' ' => ' ',
                _ => char.ToLowerInvariant(c),
            });
        }
        return sb.ToString();
    }

    // ---- patterns (applied to folded text) -----------------------------------------------------------------

    private const string Months =
        "janv|jan|fevr|feb|mars|mar|avr|apr|mai|may|juin|jun|juil|jul|aout|aug|sept|sep|oct|nov|dec";

    /// <summary>"15/10/2026", "29-10-26", "24 août 2026", "1er juin 2026", with group names prefixed by <paramref name="p"/>.</summary>
    private static string Date(string p) =>
        $@"(?:(?<!\d)(?<{p}d>\d{{1,2}})[/.-](?<{p}m>\d{{1,2}})[/.-](?<{p}y>\d{{4}}|\d{{2}})(?!\d)" +
        $@"|(?<!\d)(?<{p}d>\d{{1,2}})(?:er)?\s+(?<{p}mn>{Months})[a-z]*\.?\s+(?<{p}y>\d{{4}})(?!\d))";

    private const string Separator = @"\s*(?:le\s+)?:?\s*";

    private static readonly Regex ArrivalRegex = new(
        @"\b(?:date\s+d'\s*arrivee|arrivee|date\s+of\s+arrival|arrival\s+date|arrival|check[\s-]?in)" + Separator + Date("a"),
        RegexOptions.Compiled);

    private static readonly Regex DepartureRegex = new(
        @"\b(?:date\s+de\s+depart|depart|date\s+of\s+departure|departure\s+date|departure|check[\s-]?out)" + Separator + Date("a"),
        RegexOptions.Compiled);

    /// <summary>"Du 18/06/2026 au 19/06/2026".</summary>
    private static readonly Regex FromToRegex = new(
        @"\bdu\s+" + Date("a") + @"\s+au\s+" + Date("b"),
        RegexOptions.Compiled);

    /// <summary>"15/10/2026 - 16/10/2026", "12 nov. 2026 - à 13 nov. 2026".</summary>
    private static readonly Regex DashRangeRegex = new(
        Date("a") + @"\s*-\s*(?:a\s+)?" + Date("b"),
        RegexOptions.Compiled);

    private static readonly Regex[] TotalLabels =
    [
        new(@"\bmontant\s+total\s+t\.?\s*t\.?\s*c\b\.?", RegexOptions.Compiled),
        new(@"\btotal\s+t\.?\s*t\.?\s*c\b\.?", RegexOptions.Compiled),
        new(@"^\s*total\b", RegexOptions.Compiled),
    ];

    /// <summary>"161,91", "5.53", "1 234,56", "124 ,33"; a leading minus marks a payment or discount.</summary>
    [GeneratedRegex(@"(?<![\d.,])(?<sign>-\s?)?(?<int>\d{1,3}(?: \d{3})+|\d+) ?[.,](?<dec>\d{2})(?!\d)")]
    private static partial Regex AmountRegex();
}
