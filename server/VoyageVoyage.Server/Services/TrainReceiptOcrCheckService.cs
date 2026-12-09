using System.Globalization;
using Microsoft.Extensions.Options;
using VoyageVoyage.Server.Models;

namespace VoyageVoyage.Server.Services;

/// <summary>
/// Cross-checks a train receipt (SNCF Connect PDF) against its expense. The receipt can hold
/// several journeys (each with an outbound and an optional return leg) and an order total:
/// the expense is fine as soon as one of them matches it. The PDF text layer is read, not
/// OCR'd, so there is no confidence threshold.
/// </summary>
public sealed class TrainReceiptOcrCheckService(
    HttpClient httpClient,
    IOptions<ReceiptOcrOptions> options,
    ILogger<TrainReceiptOcrCheckService> logger) : IReceiptOcrCheckService
{
    private readonly ReceiptOcrOptions settings = options.Value;

    public async Task<ReceiptOcrCheck?> CheckAsync(Expense expense, IFormFile file, string contentType, CancellationToken cancellationToken = default)
    {
        if (!settings.IsEnabled
            || expense.Category != ExpenseCategory.Train
            || !string.Equals(contentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
            return null;

        var result = await ReceiptOcrFunction.PostAsync<TrainReceiptOcrResult>(
            httpClient, settings, settings.GetEndpoint(ReceiptOcrOptions.TrainReceiptPath), expense, file, contentType, logger, cancellationToken);
        return result is null ? null : Compare(expense, result);
    }

    /// <summary>
    /// Null when the expense matches one journey (date of either leg and its price) or the whole
    /// order (date of any leg and the total). Otherwise reports the differences with the closest
    /// candidate: the first one matching the date or the amount, else the first journey.
    /// Values that could not be read (missing dates or price) never count as a difference.
    /// </summary>
    internal static ReceiptOcrCheck? Compare(Expense expense, TrainReceiptOcrResult ocr)
    {
        var scored = Candidates(ocr)
            .Select(c => (
                Candidate: c,
                DateMatches: c.Dates.Count == 0 || c.Dates.Contains(expense.Date),
                AmountMatches: c.Amount is not { } amount || Math.Abs(amount - expense.Amount) < 0.01m))
            .ToList();

        if (scored.Count == 0 || scored.Any(s => s.DateMatches && s.AmountMatches))
            return null;

        // OrderBy is stable: on a tie the earliest candidate (document order, total last) wins.
        var closest = scored.OrderByDescending(s => (s.DateMatches ? 1 : 0) + (s.AmountMatches ? 1 : 0)).First();

        var mismatches = new List<ReceiptOcrMismatch>();
        if (!closest.DateMatches)
        {
            mismatches.Add(new ReceiptOcrMismatch(
                ReceiptOcrField.Date,
                expense.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                closest.Candidate.Dates[0].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
        }
        if (!closest.AmountMatches)
        {
            mismatches.Add(new ReceiptOcrMismatch(
                ReceiptOcrField.Amount,
                expense.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                closest.Candidate.Amount!.Value.ToString("0.00", CultureInfo.InvariantCulture)));
        }
        return new ReceiptOcrCheck(mismatches);
    }

    /// <summary>
    /// Each journey (dates of its legs, its price), then the whole order (dates of every leg, the total).
    /// When the extractor flagged the receipt for review, per-journey prices may be attributed to the
    /// wrong journey, so they are ignored and only dates and the total are compared.
    /// </summary>
    private static List<Candidate> Candidates(TrainReceiptOcrResult ocr)
    {
        var journeys = ocr.Journeys ?? [];
        var candidates = journeys
            .Select(j => new Candidate(LegDates(j).ToList(), ocr.NeedsReview ? null : j.Amount))
            .ToList();

        if (ocr.Total is { } total)
            candidates.Add(new Candidate(journeys.SelectMany(LegDates).Distinct().ToList(), total));

        return candidates;
    }

    private static IEnumerable<DateOnly> LegDates(TrainJourneyOcrResult journey)
    {
        yield return DateOnly.FromDateTime(journey.Departure);
        if (journey.Return is { } returnDeparture)
            yield return DateOnly.FromDateTime(returnDeparture);
    }

    /// <param name="Dates">Dates the expense may carry; empty when unknown (never a difference).</param>
    /// <param name="Amount">Price; null when unknown (never a difference).</param>
    private sealed record Candidate(IReadOnlyList<DateOnly> Dates, decimal? Amount);

    /// <summary>Subset of the OCR function response (VoyageOcr TrainReceiptResult) used here.</summary>
    internal sealed record TrainReceiptOcrResult(
        decimal? Total,
        IReadOnlyList<TrainJourneyOcrResult>? Journeys,
        bool NeedsReview);

    /// <summary>Subset of VoyageOcr TrainJourney: departures are local times.</summary>
    internal sealed record TrainJourneyOcrResult(DateTime Departure, DateTime? Return, decimal? Amount);
}
