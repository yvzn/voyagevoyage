using VoyageOcr.Core.Ocr;

namespace VoyageOcr.Tests;

/// <summary>Extraction rules on OCR-like text (no image, no Tesseract).</summary>
public class MealReceiptExtractorTests
{
    private const string SoNat = """
        So Nat - Notre Dame de
        Lorette
        5 rue Bourdaloue
        75009 Paris
        NOTE DE FRAIS - 1
        JUSTIFICATIF NON VALABLE POUR
        ENCAISSEMENT
        Vente - Commande yvan 17/09/2026 12:19:48
        1 Repas 15,00€ 15,00€
        TVA 10.0%(B) 13,64€ 1,36€ 15,00€
        Total HT 13,64€ 1,36€ 15,00€
        Total TTC 15,00€
        B0649 mly--1(NF525)
        7747BB1B-E4C6-4962-8B20-468328CED2C5-B1875
        17/09/2026 12:19:30
        SIRET: 82153528300021
        Version 7.7.0
        """;

    private const string Cocottes = """
        Cocottes Gourmandes - Cantine française
        Siret 93937016900012
        Tél +33 7 69 36 59 35
        N°40766 - Sur place
        24/09/2026 12:22
        Par : Jus - Caisse C
        1 Formule 15,9 15,90
        TOTAL : 15,90€
        HT TVA TTC
        TVA 10% 14,45 1,45 15,90
        1 article
        Merci de votre visite !
        """;

    [Fact]
    public void SoNat_text_gives_date_and_total()
    {
        var result = TestSupport.Extractor().Extract(OcrResult.FromText(SoNat));

        Assert.Equal(new DateOnly(2026, 9, 17), result.Date);
        Assert.Equal(15.00m, result.Amount);
        Assert.False(result.NeedsReview);
    }

    [Fact]
    public void Cocottes_text_gives_date_and_total()
    {
        var result = TestSupport.Extractor().Extract(OcrResult.FromText(Cocottes));

        Assert.Equal(new DateOnly(2026, 9, 24), result.Date);
        Assert.Equal(15.90m, result.Amount);
        Assert.False(result.NeedsReview);
    }

    [Theory]
    [InlineData("Total TTC 15,006")]   // € read as 6
    [InlineData("Total TTC 15,00E")]   // € read as E
    [InlineData("Total TTC 15,O0€")]   // 0 read as letter O
    [InlineData("Total TTC 15 ,00 €")] // stray spaces
    [InlineData("TOTAL TTC 15.00 EUR")]
    [InlineData("Totai TTC 15,00€")]   // L read as i
    [InlineData("TOTAL : 15,008")]     // € read as 8
    public void Common_ocr_misreads_are_repaired(string totalLine)
    {
        var text = $"17/09/2026 12:19\n1 Repas 15,00\nTotal HT 13,64\n{totalLine}";

        var result = TestSupport.Extractor().Extract(OcrResult.FromText(text));

        Assert.Equal(15.00m, result.Amount);
    }

    [Fact]
    public void Ht_and_change_lines_lose_against_total()
    {
        const string text = """
            12/09/2026 20:41
            Total HT 40,91
            TVA 10% 4,09
            TOTAL TTC 45,00
            ESPECES 50,00
            RENDU 5,00
            """;

        var result = TestSupport.Extractor().Extract(OcrResult.FromText(text));

        Assert.Equal(45.00m, result.Amount);
    }

    [Fact]
    public void Sum_of_items_including_discount_confirms_total_without_keyword()
    {
        // Garbled total keyword ("Hot Te" for "Tot"), but items 2,60 + 3,50 + 8,50 - 1,46 = 13,14.
        const string text = """
            25/08/2026 12:30
            1 x San Pellegrino 2,60 A
            1 x Cookie Blanc 3,50 B
            1 x Poulet Avocat 8,50 B
            - Remise globale 10 % - -1,46
            Hot Te 14,14
            Carte 13,14
            """;

        var result = TestSupport.Extractor().Extract(OcrResult.FromText(text), includeDebug: true);

        Assert.Equal(13.14m, result.Amount);
        Assert.Contains("sum of items", result.Debug!.AmountCandidates[0].Reasons);
    }

    [Fact]
    public void Phone_and_version_numbers_are_penalised()
    {
        var ocr = new OcrResult(
        [
            new OcrLine("TEL:01.40.12. 11,10", 20, 90),
            new OcrLine("Phare version : 70,34", 20, 90),
            new OcrLine("17-09-2026 19:54", 20, 90),
            new OcrLine("Plat 12,50", 20, 90),
            new OcrLine("12,50", 34, 90),
        ], 90);

        var result = TestSupport.Extractor().Extract(ocr, includeDebug: true);

        Assert.Equal(12.50m, result.Amount);
        Assert.All(result.Debug!.AmountCandidates.Where(c => c.Value is 11.10m or 70.34m), c => Assert.True(c.Score < 0));
    }

    [Fact]
    public void Larger_font_breaks_tie_without_keyword()
    {
        var ocr = new OcrResult(
        [
            new OcrLine("12/09/2026", 20, 90),
            new OcrLine("Plat 12,50", 20, 90),
            new OcrLine("Dessert 6,00", 20, 90),
            new OcrLine("18,50", 34, 90),
        ], 90);

        var result = TestSupport.Extractor().Extract(ocr);

        Assert.Equal(18.50m, result.Amount);
    }

    [Theory]
    [InlineData("17.09.2026", 2026, 9, 17)]
    [InlineData("17-09-26", 2026, 9, 17)]
    [InlineData("2026-09-17", 2026, 9, 17)]
    [InlineData("le 17 sept. 2026", 2026, 9, 17)]
    [InlineData("17 SEPTEMBRE 2026", 2026, 9, 17)]
    [InlineData("3 août 2026", 2026, 8, 3)]
    public void Date_formats(string line, int y, int m, int d)
    {
        var result = TestSupport.Extractor().Extract(OcrResult.FromText($"{line}\nTOTAL 10,00"));

        Assert.Equal(new DateOnly(y, m, d), result.Date);
    }

    [Fact]
    public void Future_dates_are_ignored_and_recent_date_beats_old_one()
    {
        // Today is 2026-10-01 in tests.
        var result = TestSupport.Extractor().Extract(OcrResult.FromText("""
            Valable jusqu'au 31/12/2027
            Client depuis 01/01/2019
            Date 05/09/2026 13:02
            TOTAL 22,00
            """));

        Assert.Equal(new DateOnly(2026, 9, 5), result.Date);
        Assert.True(result.DateConfidence >= 0.7);
        Assert.DoesNotContain(result.Warnings, w => w.Contains("older than"));
    }

    [Fact]
    public void Old_date_is_returned_but_flagged_for_review()
    {
        // Real receipt layout, printed 10 years before "today" (2026-10-01 in tests).
        var result = TestSupport.Extractor().Extract(OcrResult.FromText("""
            A LIVRER
            LE 24/03/2016
            A 17:56
            MONTANT TOTAL : 58.10 €
            A REGLER TTC : 58.10 €
            24/03/2016 17:16:36
            """));

        Assert.Equal(new DateOnly(2016, 3, 24), result.Date);
        Assert.Equal(58.10m, result.Amount);
        Assert.True(result.NeedsReview);
        Assert.True(result.DateConfidence < 0.7);
        Assert.Contains("Date 2016-03-24 is older than 365 days", result.Warnings);
    }

    [Fact]
    public void Old_date_still_forces_review_with_low_threshold()
    {
        var result = TestSupport.Extractor(new() { ReviewThreshold = 0.3 })
            .Extract(OcrResult.FromText("24/03/2016 17:16\nTOTAL 10,00"));

        Assert.True(result.NeedsReview);
    }

    [Fact]
    public void Date_parts_are_not_read_as_amounts()
    {
        var result = TestSupport.Extractor().Extract(OcrResult.FromText("17.09.2026\nTOTAL 9,50"));

        Assert.Equal(9.50m, result.Amount);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Nothing_found_needs_review()
    {
        var result = TestSupport.Extractor().Extract(OcrResult.FromText("Merci de votre visite"));

        Assert.Null(result.Date);
        Assert.Null(result.Amount);
        Assert.True(result.NeedsReview);
    }
}
