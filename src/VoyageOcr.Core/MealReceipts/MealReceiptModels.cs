using System.Text.Json.Serialization;

namespace VoyageOcr.Core.MealReceipts;

public sealed class MealReceiptOptions
{
    /// <summary>Receipts older than this are treated as implausible dates.</summary>
    public int MaxReceiptAgeDays { get; set; } = 365;

    /// <summary>Amounts above this are kept but flagged for review.</summary>
    public decimal MaxPlausibleAmount { get; set; } = 1000m;

    /// <summary>Field confidence below this sets <see cref="MealReceiptResult.NeedsReview"/>.</summary>
    public double ReviewThreshold { get; set; } = 0.7;
}

public sealed record MealReceiptResult
{
    /// <summary>Receipt date (local, no time).</summary>
    public DateOnly? Date { get; init; }

    /// <summary>Total amount including VAT, in EUR.</summary>
    public decimal? Amount { get; init; }

    public double DateConfidence { get; init; }
    public double AmountConfidence { get; init; }

    /// <summary>True when a human should check the values.</summary>
    public bool NeedsReview { get; init; }

    public IReadOnlyList<string> Warnings { get; init; } = [];

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MealReceiptDebug? Debug { get; init; }
}

public sealed record MealReceiptDebug(
    string OcrText,
    float OcrConfidence,
    IReadOnlyList<DateCandidate> DateCandidates,
    IReadOnlyList<AmountCandidate> AmountCandidates);

public sealed record DateCandidate(DateOnly Value, int Score, int Occurrences, string Line);

public sealed record AmountCandidate(decimal Value, int Score, int Occurrences, string Line, IReadOnlyList<string> Reasons);
