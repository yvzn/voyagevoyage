using VoyageOcr.Core.MealReceipts;
using VoyageOcr.Core.Ocr;
using Microsoft.Extensions.Options;
using Xunit.Abstractions;

namespace VoyageOcr.Tests;

/// <summary>
/// End-to-end on real scanned receipts in test/samples (Tesseract + extraction).
/// Add a file there and one InlineData row per new sample.
/// </summary>
public sealed class SampleReceiptTests(ITestOutputHelper output, SampleReceiptTests.OcrFixture fixture)
    : IClassFixture<SampleReceiptTests.OcrFixture>
{
    public sealed class OcrFixture : IDisposable
    {
        public TesseractOcrEngine Engine { get; } = new(Options.Create(new TesseractOcrOptions()));
        public void Dispose() => Engine.Dispose();
    }

    private readonly OcrFixture _fixture = fixture;

    [Theory]
    [InlineData("Repas 15,00.png", "2026-09-17", "15.00")]
    [InlineData("Repas 15,90.png", "2026-09-24", "15.90")]
    [InlineData("Repas 15,90.jpg", "2026-09-24", "15.90")] // JPEG q80 copy of the PNG
    [InlineData("Repas 19,50.png", "2026-09-17", "19.50")]
    [InlineData("Repas 32,50.png", "2026-09-25", "32.50")]
    [InlineData("Repas 13,14.png", "2026-08-25", "13.14")]
    [InlineData("Repas 17,00.png", "2026-08-24", "17.00")]
    public async Task Sample_receipt(string file, string expectedDate, string expectedAmount)
    {
        var result = await Read(file);

        Assert.Equal(DateOnly.Parse(expectedDate), result.Date);
        Assert.Equal(decimal.Parse(expectedAmount, System.Globalization.CultureInfo.InvariantCulture), result.Amount);
        Assert.False(result.NeedsReview);
    }

    /// <summary>
    /// Faint dot-matrix print (Maison Zhang, real values 2026-08-24 / 25,50): the date line is unreadable for
    /// Tesseract. The amount is recovered via the items-sum check, but the receipt must be flagged for review.
    /// </summary>
    [Fact]
    public async Task Unreadable_receipt_is_flagged_for_review()
    {
        var result = await Read("Repas 25,50.png");

        Assert.True(result.NeedsReview);
        Assert.True(result.Date is null || result.Date == new DateOnly(2026, 8, 24));
        Assert.Equal(25.50m, result.Amount);
    }

    private async Task<MealReceiptResult> Read(string file)
    {
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "samples", file));
        var reader = new MealReceiptReader(_fixture.Engine, TestSupport.Extractor());

        var result = await reader.ReadAsync(bytes, includeDebug: true);

        output.WriteLine(result.Debug!.OcrText);
        output.WriteLine($"--- OCR conf {result.Debug.OcrConfidence:0.0}");
        foreach (var c in result.Debug.AmountCandidates)
            output.WriteLine($"amount {c.Value} score {c.Score} [{string.Join(", ", c.Reasons)}] '{c.Line}'");
        foreach (var c in result.Debug.DateCandidates)
            output.WriteLine($"date {c.Value} score {c.Score} '{c.Line}'");
        output.WriteLine($"=> {result.Date} {result.Amount} dateConf {result.DateConfidence} amountConf {result.AmountConfidence} review {result.NeedsReview}");
        return result;
    }
}
