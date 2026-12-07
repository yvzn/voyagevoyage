using VoyageOcr.Core.Ocr;
using Microsoft.Extensions.Options;

namespace VoyageOcr.Core.MealReceipts;

/// <summary>Pure extraction logic: OCR lines in, date + total TTC out. No image / OCR dependency, unit-testable.</summary>
public sealed class MealReceiptExtractor(TimeProvider timeProvider, IOptions<MealReceiptOptions> options)
{
    private readonly MealReceiptOptions _options = options.Value;

    public MealReceiptResult Extract(OcrResult ocr, bool includeDebug = false)
    {
        var warnings = new List<string>();
        var normalized = ocr.Lines.Select(l => TextNormalizer.Normalize(l.Text)).ToList();
        var today = DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);

        var dates = DateFinder.Find(normalized, today, _options.MaxReceiptAgeDays, warnings);
        var amounts = AmountFinder.Find(ocr.Lines, normalized);

        var (date, dateConfidence) = PickDate(dates, warnings);
        var (amount, amountConfidence) = PickAmount(amounts, warnings);

        var needsReview = dateConfidence < _options.ReviewThreshold || amountConfidence < _options.ReviewThreshold;

        return new MealReceiptResult
        {
            Date = date,
            Amount = amount,
            DateConfidence = Math.Round(dateConfidence, 2),
            AmountConfidence = Math.Round(amountConfidence, 2),
            NeedsReview = needsReview,
            Warnings = warnings,
            Debug = includeDebug ? new MealReceiptDebug(ocr.Text, ocr.MeanConfidence, dates, amounts) : null,
        };
    }

    private static (DateOnly?, double) PickDate(IReadOnlyList<DateCandidate> dates, List<string> warnings)
    {
        if (dates.Count == 0)
        {
            warnings.Add("No date found");
            return (null, 0);
        }

        var best = dates[0];
        if (dates.Count == 1)
            return (best.Value, best.Score >= 3 ? 0.95 : 0.85);

        // Several distinct dates: confidence = share of the best one.
        var total = dates.Sum(d => Math.Max(d.Score, 0));
        var share = total == 0 ? 0 : (double)best.Score / total;
        if (dates[1].Score == best.Score)
            warnings.Add($"Ambiguous date: {best.Value:yyyy-MM-dd} vs {dates[1].Value:yyyy-MM-dd}");
        return (best.Value, Math.Clamp(share, 0, 0.9));
    }

    private (decimal?, double) PickAmount(IReadOnlyList<AmountCandidate> amounts, List<string> warnings)
    {
        if (amounts.Count == 0)
        {
            warnings.Add("No amount found");
            return (null, 0);
        }

        var best = amounts[0];
        var margin = amounts.Count > 1 ? best.Score - amounts[1].Score : best.Score;

        var confidence = 0.4 + 0.08 * margin;
        if (AmountFinder.IsVatConfirmed(best)) confidence += 0.15;
        if (best.Score >= 6) confidence += 0.1;
        if (best.Score <= 0) confidence = Math.Min(confidence, 0.3); // no "total" signal at all
        confidence = Math.Clamp(confidence, 0, 0.99);

        if (margin == 0) warnings.Add($"Ambiguous amount: {best.Value} vs {amounts[1].Value}");
        if (best.Value > _options.MaxPlausibleAmount)
        {
            warnings.Add($"Amount {best.Value} above plausible maximum {_options.MaxPlausibleAmount}");
            confidence = Math.Min(confidence, 0.5);
        }

        return (best.Value, confidence);
    }
}
