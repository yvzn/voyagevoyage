using System.Globalization;
using System.Text.RegularExpressions;
using VoyageOcr.Core.TrainReceipts;
using Xunit.Abstractions;

namespace VoyageOcr.Tests;

public sealed class TrainReceiptTests(ITestOutputHelper output)
{
    private readonly TrainReceiptReader _reader = new(new TrainReceiptExtractor());

    /// <summary>Layout of a real receipt: 2 round trips, 2 booking refs, an exchange fee folded into the prices.</summary>
    [Fact]
    public void Two_round_trips_same_price()
    {
        var pdf = new SncfReceiptPdfBuilder()
            .RoundTrip("Nantes", "Paris Montparnasse", "2026-09-17 08:04", "2026-09-18 16:39", 114.50m)
            .RoundTrip("Nantes", "Paris Montparnasse", "2026-09-24 08:04", "2026-09-25 16:39", 114.50m)
            .Build();

        var result = Read(pdf);

        Assert.False(result.NeedsReview);
        Assert.Equal(229.00m, result.Total);
        Assert.Equal(
            [
                new TrainJourney("Nantes", "Paris Montparnasse", new(2026, 9, 17, 8, 4, 0), new(2026, 9, 18, 16, 39, 0), 114.50m),
                new TrainJourney("Nantes", "Paris Montparnasse", new(2026, 9, 24, 8, 4, 0), new(2026, 9, 25, 16, 39, 0), 114.50m),
            ],
            result.Journeys);
    }

    [Fact]
    public void Two_round_trips_different_prices()
    {
        var pdf = new SncfReceiptPdfBuilder()
            .RoundTrip("Nantes", "Paris Montparnasse", "2026-10-15 08:04", "2026-10-16 16:39", 128.50m)
            .RoundTrip("Nantes", "Paris Montparnasse", "2026-10-29 08:04", "2026-10-30 16:19", 76.00m)
            .Build();

        var result = Read(pdf);

        Assert.False(result.NeedsReview);
        Assert.Equal(204.50m, result.Total);
        Assert.Equal([128.50m, 76.00m], result.Journeys.Select(j => j.Amount));
        Assert.Equal(new DateTime(2026, 10, 30, 16, 19, 0), result.Journeys[1].Return);
    }

    [Fact]
    public void One_way_trips_have_no_return()
    {
        var pdf = new SncfReceiptPdfBuilder()
            .OneWay("Paris Gare de Lyon", "Lyon Part Dieu", "2026-11-03 07:00", 59.00m)
            .OneWay("Lyon Part Dieu", "Paris Gare de Lyon", "2026-11-04 18:30", 45.00m)
            .Build();

        var result = Read(pdf);

        Assert.False(result.NeedsReview);
        Assert.Equal(2, result.Journeys.Count);
        Assert.All(result.Journeys, j => Assert.Null(j.Return));
        Assert.Equal(("Paris Gare de Lyon", "Lyon Part Dieu", 59.00m), (result.Journeys[0].From, result.Journeys[0].To, result.Journeys[0].Amount));
        Assert.Equal(("Lyon Part Dieu", "Paris Gare de Lyon", 45.00m), (result.Journeys[1].From, result.Journeys[1].To, result.Journeys[1].Amount));
    }

    [Fact]
    public void Outbound_and_return_priced_separately_are_added_up()
    {
        var pdf = new SncfReceiptPdfBuilder()
            .RoundTrip("Nantes", "Paris Montparnasse", "2026-09-17 08:04", "2026-09-18 16:39", 60.00m, 54.50m)
            .Build();

        var result = Read(pdf);

        Assert.False(result.NeedsReview);
        Assert.Equal(114.50m, Assert.Single(result.Journeys).Amount);
    }

    [Fact]
    public void Amounts_not_matching_the_total_need_review()
    {
        var pdf = new SncfReceiptPdfBuilder()
            .RoundTrip("Nantes", "Paris Montparnasse", "2026-09-17 08:04", "2026-09-18 16:39", 114.50m)
            .Total(120.00m)
            .Build();

        var result = Read(pdf);

        Assert.True(result.NeedsReview);
        Assert.Contains(result.Warnings, w => w.Contains("do not add up"));
        Assert.Equal(114.50m, Assert.Single(result.Journeys).Amount);
    }

    [Fact]
    public void Trip_without_price_needs_review()
    {
        var pdf = new SncfReceiptPdfBuilder()
            .RoundTrip("Nantes", "Paris Montparnasse", "2026-09-17 08:04", "2026-09-18 16:39")
            .Total(114.50m)
            .Build();

        var result = Read(pdf);

        Assert.True(result.NeedsReview);
        Assert.Null(Assert.Single(result.Journeys).Amount);
    }

    [Fact]
    public void Pdf_without_text_layer_needs_review()
    {
        var result = Read(SncfReceiptPdfBuilder.Blank());

        Assert.True(result.NeedsReview);
        Assert.Empty(result.Journeys);
        Assert.Contains(result.Warnings, w => w.Contains("no text layer"));
    }

    [Fact]
    public void Not_a_pdf_throws_InvalidDataException()
    {
        Assert.Throws<InvalidDataException>(() => _reader.Read("not a pdf"u8.ToArray()));
    }

    /// <summary>
    /// Real receipts, kept out of git (personal data): drop them in test/samples/private/ named like
    /// "..._SNCFCONNECT 229,00.pdf" (total at the end). Passes trivially when the folder is empty.
    /// </summary>
    [Fact]
    public void Private_real_samples()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "samples", "private");
        var files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.pdf") : [];
        output.WriteLine($"{files.Length} private sample(s) in {folder}");

        foreach (var file in files)
        {
            var result = Read(File.ReadAllBytes(file));
            var expected = Regex.Match(Path.GetFileNameWithoutExtension(file), @"(\d+,\d{2})$");

            Assert.False(result.NeedsReview, $"{Path.GetFileName(file)}: {string.Join("; ", result.Warnings)}");
            Assert.NotEmpty(result.Journeys);
            if (expected.Success)
                Assert.Equal(decimal.Parse(expected.Value, CultureInfo.GetCultureInfo("fr-FR")), result.Total);
        }
    }

    private TrainReceiptResult Read(byte[] pdf)
    {
        var result = _reader.Read(pdf, includeDebug: true);
        foreach (var line in result.Debug!.Lines) output.WriteLine(line);
        output.WriteLine($"=> total {result.Total} review {result.NeedsReview} [{string.Join("; ", result.Warnings)}]");
        foreach (var j in result.Journeys) output.WriteLine($"   {j}");
        return result;
    }
}
