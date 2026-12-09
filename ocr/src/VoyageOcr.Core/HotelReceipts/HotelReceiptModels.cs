using System.Text.Json.Serialization;

namespace VoyageOcr.Core.HotelReceipts;

public sealed record HotelReceiptResult
{
    /// <summary>Arrival date. <c>null</c> when not found.</summary>
    public DateOnly? CheckIn { get; init; }

    /// <summary>Departure date. <c>null</c> when not found.</summary>
    public DateOnly? CheckOut { get; init; }

    /// <summary>Total of the invoice / receipt incl. taxes, in EUR. <c>null</c> when not found.</summary>
    public decimal? Total { get; init; }

    /// <summary>True when a human should check the values (missing data, inconsistent dates...).</summary>
    public bool NeedsReview { get; init; }

    public IReadOnlyList<string> Warnings { get; init; } = [];

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HotelReceiptDebug? Debug { get; init; }
}

/// <param name="Lines">Text lines rebuilt from the PDF, "p{page} y{bottom} | text".</param>
public sealed record HotelReceiptDebug(IReadOnlyList<string> Lines);
