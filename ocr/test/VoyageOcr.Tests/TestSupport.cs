using VoyageOcr.Core.MealReceipts;
using Microsoft.Extensions.Options;

namespace VoyageOcr.Tests;

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}

internal static class TestSupport
{
    /// <summary>"Today" for all tests, so sample dates stay plausible forever.</summary>
    public static readonly DateTimeOffset Today = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    public static MealReceiptExtractor Extractor(MealReceiptOptions? options = null) =>
        new(new FixedTimeProvider(Today), Options.Create(options ?? new MealReceiptOptions()));
}
