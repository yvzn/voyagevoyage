using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace VoyageOcr.Core.MealReceipts;

/// <summary>Fixes frequent OCR misreads on receipt lines before pattern matching.</summary>
public static partial class TextNormalizer
{
    /// <summary>Normalises a line for value extraction (keeps case and accents).</summary>
    public static string Normalize(string line)
    {
        var s = line
            .Replace(' ', ' ')   // no-break space
            .Replace(' ', ' ');  // narrow no-break space

        s = EuroWord().Replace(s, "€");

        // Letter O read instead of zero next to digits: "15,O0" -> "15,00".
        s = LetterOAsZero().Replace(s, "0");

        // Spaces around the decimal separator: "15 ,00" / "15, 00" -> "15,00".
        s = SpacedDecimal().Replace(s, "$1$2$3");

        // Euro sign misread as 6 / 8 / E / C / ¢ / £ glued to the cents: "15,006", "15,908" -> "15,00€", "15,90€".
        s = GluedEuro().Replace(s, "$1€");

        return s;
    }

    /// <summary>Upper-case, accent-free copy used for keyword matching.</summary>
    public static string ForKeywords(string line)
    {
        var decomposed = line.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        return sb.ToString().ToUpperInvariant();
    }

    [GeneratedRegex(@"\bEUR(OS?)?\b", RegexOptions.IgnoreCase)]
    private static partial Regex EuroWord();

    [GeneratedRegex(@"(?<=\d[,.]?)[Oo](?=[\d,.€]|\s|$)")]
    private static partial Regex LetterOAsZero();

    [GeneratedRegex(@"(?<![\d,.])(\d{1,5})\s*([,.])\s*(\d{2})(?![\d.,/])")]
    private static partial Regex SpacedDecimal();

    [GeneratedRegex(@"(?<![\d,./])(\d{1,5}[,.]\d{2})[68EeC¢£](?=\s|$|[^\w])")]
    private static partial Regex GluedEuro();
}
