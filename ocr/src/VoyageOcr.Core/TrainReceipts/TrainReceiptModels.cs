using System.Text.Json.Serialization;

namespace VoyageOcr.Core.TrainReceipts;

public sealed record TrainReceiptResult
{
    /// <summary>"Montant total (TTC)" of the order, in EUR. <c>null</c> when not found.</summary>
    public decimal? Total { get; init; }

    /// <summary>One entry per trip (outbound + optional return), in document order.</summary>
    public IReadOnlyList<TrainJourney> Journeys { get; init; } = [];

    /// <summary>True when a human should check the values (missing data, amounts not matching the total...).</summary>
    public bool NeedsReview { get; init; }

    public IReadOnlyList<string> Warnings { get; init; } = [];

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TrainReceiptDebug? Debug { get; init; }
}

/// <param name="From">Departure station of the outbound leg.</param>
/// <param name="To">Arrival station of the outbound leg (the return leg goes the other way).</param>
/// <param name="Departure">Outbound departure, local time.</param>
/// <param name="Return">Return departure, local time; <c>null</c> for a one-way trip.</param>
/// <param name="Amount">Price of this trip in EUR; <c>null</c> when it cannot be attributed.</param>
public sealed record TrainJourney(string? From, string? To, DateTime Departure, DateTime? Return, decimal? Amount);

/// <param name="Lines">Text lines rebuilt from the PDF, "p{page} y{bottom} | text".</param>
public sealed record TrainReceiptDebug(IReadOnlyList<string> Lines);

/// <summary>A word of the PDF text layer. PDF coordinates: origin bottom-left, Y grows upwards.</summary>
public sealed record PdfWord(int Page, double Left, double Bottom, double Right, string Text);

/// <summary>Words of a PDF plus each page's width (used to tell the left and right columns apart).</summary>
public sealed record PdfText(IReadOnlyList<PdfWord> Words, IReadOnlyDictionary<int, double> PageWidths);
