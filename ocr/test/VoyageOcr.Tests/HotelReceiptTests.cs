using VoyageOcr.Core.HotelReceipts;
using Xunit.Abstractions;

namespace VoyageOcr.Tests;

/// <summary>
/// Synthetic PDFs reproducing the layouts of real hotel invoices / booking receipts (positions measured on the real
/// documents), with fake personal data. Real documents are not committed.
/// </summary>
public sealed class HotelReceiptTests(ITestOutputHelper output)
{
    private readonly HotelReceiptReader _reader = new(new HotelReceiptExtractor());

    /// <summary>Expedia / Hotels.com receipt: labels left, amounts right, French month names, total incl. tax paid on site.</summary>
    [Fact]
    public void Expedia_receipt()
    {
        var pdf = new PositionedPdfBuilder()
            .Text(108, 722, "Reçu")
            .Text(108, 688, "Date de l’achat : 19 mai 2026")
            .Text(108, 574, "Date d’arrivée : 24 août 2026")
            .Text(108, 554, "Date de départ : 25 août 2026")
            .Row(392, 108, "lun. 24 août", 464, "108,00 €")
            .Row(370, 108, "Taxes et frais", 470, "10,80 €")
            .Row(347, 108, "Taxe locale", 475, "5,53 €")
            .Row(285, 108, "Total", 461, "124,33 €")
            .Row(262, 108, "Montant payé", 467, "118,80 €")
            .Row(228, 108, "À payer sur place", 475, "5,53 €")
            .Text(108, 168, "Prix affichés après l’application des économies de 14,73 €.")
            .Build();

        AssertStay(Read(pdf), new(2026, 8, 24), new(2026, 8, 25), 124.33m);
    }

    /// <summary>Hotels.com: a bonus night is a negative line; the total is what is left to pay.</summary>
    [Fact]
    public void Hotels_com_receipt_with_bonus_night()
    {
        var pdf = new PositionedPdfBuilder()
            .Text(108, 571, "Date d’arrivée : 4 juin 2026")
            .Text(108, 551, "Date de départ : 5 juin 2026")
            .Row(403, 108, "jeu. 4 juin", 468, "131,72 €")
            .Row(301, 108, "Nuit bonus utilisée", 464, "-131,72 €")
            .Row(250, 108, "Total", 468, "18,70 €")
            .Build();

        AssertStay(Read(pdf), new(2026, 6, 4), new(2026, 6, 5), 18.70m);
    }

    /// <summary>Mews invoice: stay range on the "Séjour" line, payments as negative totals further down.</summary>
    [Fact]
    public void Mews_invoice()
    {
        var pdf = new PositionedPdfBuilder()
            .Text(14, 659, "Date d'émission 15/10/2026 19:56:15")
            .Text(18, 480, "Séjour 80041 (1234567890, JEAN DUPONT, 15/10/2026 - 16/10/2026, QUEEN PATIO, 211)")
            .Text(49, 469, "Séjour Forfait (15/10/2026) 15/10/2026 - 140,10 € 14,01 € 154,11 € 1 154,11 €")
            .Row(411, 26, "TOTAL", 530, "161,91 €")
            .Text(219, 359, "Total 147,90 € 14,01 € 161,91 €")
            .Row(297, 26, "Total", 533, "−161,91 €")
            .Row(265, 26, "SOLDE", 541, "0,00 €")
            .Build();

        AssertStay(Read(pdf), new(2026, 10, 15), new(2026, 10, 16), 161.91m);
    }

    /// <summary>Accor (ibis) invoice: "Du ... au ...", "Total TTC EURO" on a line shared with the VAT table header.</summary>
    [Fact]
    public void Accor_invoice()
    {
        var pdf = new PositionedPdfBuilder()
            .Text(20, 653, "Facture n° 218229 du 18/06/2026")
            .Text(20, 640, "Séjour de : Mr DUPONT JEAN Du 18/06/2026 au 19/06/2026")
            .Text(19, 570, "Date Prestation Ch QTT P.U HT Remise% Montant P.U HT Tva Total HT Total TTC")
            .Text(17, 494, "18/06/2026 Taxe Départementale 110 1 0,17 0,17 D 0,17 0,17")
            .Text(17, 482, "18/06/2026 RB1 - Flexible BB (1 pers.) 110 1 243,63 5,00 -12,18 231,45 H 231,45 254,60")
            .Text(17, 469, "18/06/2026 Carte Bancaire 0,00 -260,13")
            .Text(35, 365, "Code Taux Base HT Mt TVA").Row(365, 387, "Total TTC EURO", 589, "260,13")
            .Row(348, 387, "Total déjà versé EURO", 589, "260,13")
            .Row(331, 387, "Net à payer", 601, "0,00")
            .Text(57, 319, "Total 236,98 23,15")
            .Build();

        AssertStay(Read(pdf), new(2026, 6, 18), new(2026, 6, 19), 260.13m);
    }

    /// <summary>Opera-style English invoice: two-digit years, dot decimals.</summary>
    [Fact]
    public void English_invoice_with_short_dates()
    {
        var pdf = new PositionedPdfBuilder()
            .Text(36, 585, "Date of arrival : 29-10-26")
            .Text(36, 573, "Departure Date : 30-10-26")
            .Text(400, 366, "Total 5.53 5.53")
            .Text(394, 346, "Balance 0.00 EUR")
            .Text(41, 273, "Total 5.53 0.00 5.53")
            .Build();

        AssertStay(Read(pdf), new(2026, 10, 29), new(2026, 10, 30), 5.53m);
    }

    /// <summary>Independent hotel: "Arrivée / Départ" labels, "Montant Total T.T.C." wins over the VAT table "TOTAL".</summary>
    [Fact]
    public void Independent_hotel_invoice()
    {
        var pdf = new PositionedPdfBuilder()
            .Text(35, 633, "Arrivée : 04/05/2026")
            .Text(35, 621, "Départ : 05/05/2026")
            .Text(460, 571, "Paris , le 05/05/2026")
            .Text(92, 523, "1 TAXE DE SEJOUR 8,45 8,45")
            .Row(265, 323, "Montant Total T.T.C. en Euros", 520, "168,45")
            .Text(40, 208, "TOTAL 14,55 153,90 168,45")
            .Text(323, 83, "PRIX NET A PAYER EN EUROS 0,00")
            .Build();

        AssertStay(Read(pdf), new(2026, 5, 4), new(2026, 5, 5), 168.45m);
    }

    /// <summary>Hotels.com itinerary: no arrival / departure label next to the dates, only a header range.</summary>
    [Fact]
    public void Hotels_com_itinerary_range()
    {
        var pdf = new PositionedPdfBuilder()
            .Text(108, 661, "Séjour Saint-Ouen")
            .Text(108, 638, "12 nov. 2026 - à 13 nov. 2026")
            .Text(108, 489, "Arrivée Départ")
            .Text(108, 469, "jeu. 12 nov. ven. 13 nov.")
            .Row(300, 108, "Total", 468, "143,26 €")
            .Build();

        AssertStay(Read(pdf), new(2026, 11, 12), new(2026, 11, 13), 143.26m);
    }

    [Fact]
    public void Thousands_separator_and_spaced_decimal()
    {
        var pdf = new PositionedPdfBuilder()
            .Text(36, 600, "Check-in : 01/03/2026")
            .Text(36, 588, "Check-out : 08/03/2026")
            .Row(300, 36, "Total", 450, "1 234 ,56 €")
            .Build();

        AssertStay(Read(pdf), new(2026, 3, 1), new(2026, 3, 8), 1234.56m);
    }

    [Fact]
    public void Missing_dates_need_review()
    {
        var pdf = new PositionedPdfBuilder().Row(300, 36, "Total", 450, "99,00 €").Build();

        var result = Read(pdf);

        Assert.True(result.NeedsReview);
        Assert.Equal(99.00m, result.Total);
        Assert.Null(result.CheckIn);
        Assert.Contains(result.Warnings, w => w.Contains("check-in"));
    }

    [Fact]
    public void Check_out_before_check_in_needs_review()
    {
        var pdf = new PositionedPdfBuilder()
            .Text(36, 600, "Arrivée : 05/05/2026")
            .Text(36, 588, "Départ : 04/05/2026")
            .Row(300, 36, "Total", 450, "99,00 €")
            .Build();

        var result = Read(pdf);

        Assert.True(result.NeedsReview);
        Assert.Contains(result.Warnings, w => w.Contains("not after check-in"));
    }

    [Fact]
    public void Missing_total_needs_review()
    {
        var pdf = new PositionedPdfBuilder()
            .Text(36, 600, "Arrivée : 04/05/2026")
            .Text(36, 588, "Départ : 05/05/2026")
            .Build();

        var result = Read(pdf);

        Assert.True(result.NeedsReview);
        Assert.Null(result.Total);
        Assert.Contains(result.Warnings, w => w.Contains("No total"));
    }

    [Fact]
    public void Pdf_without_text_layer_needs_review()
    {
        var result = Read(SncfReceiptPdfBuilder.Blank());

        Assert.True(result.NeedsReview);
        Assert.Contains(result.Warnings, w => w.Contains("no text layer"));
    }

    [Fact]
    public void Not_a_pdf_throws_InvalidDataException()
    {
        Assert.Throws<InvalidDataException>(() => _reader.Read("not a pdf"u8.ToArray()));
    }

    /// <summary>
    /// Real documents, kept out of git (personal data): drop them in test/samples/private/hotel/, or point the
    /// HOTEL_SAMPLES_DIR environment variable at a folder. Passes trivially when there are none.
    /// </summary>
    [Fact]
    public void Private_real_samples()
    {
        var folder = Environment.GetEnvironmentVariable("HOTEL_SAMPLES_DIR") is { Length: > 0 } dir
            ? dir
            : Path.Combine(AppContext.BaseDirectory, "samples", "private", "hotel");
        var files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.pdf", new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive }) : [];
        output.WriteLine($"{files.Length} private sample(s) in {folder}");

        foreach (var file in files)
        {
            var result = _reader.Read(File.ReadAllBytes(file));
            output.WriteLine($"{Path.GetFileName(file)}: {result.CheckIn} -> {result.CheckOut}, {result.Total} [{string.Join("; ", result.Warnings)}]");
            Assert.False(result.NeedsReview, $"{Path.GetFileName(file)}: {string.Join("; ", result.Warnings)}");
        }
    }

    private static void AssertStay(HotelReceiptResult result, DateOnly checkIn, DateOnly checkOut, decimal total)
    {
        Assert.Empty(result.Warnings);
        Assert.False(result.NeedsReview);
        Assert.Equal((checkIn, checkOut, total), (result.CheckIn, result.CheckOut, result.Total));
    }

    private HotelReceiptResult Read(byte[] pdf)
    {
        var result = _reader.Read(pdf, includeDebug: true);
        foreach (var line in result.Debug!.Lines) output.WriteLine(line);
        output.WriteLine($"=> {result.CheckIn} -> {result.CheckOut} total {result.Total} review {result.NeedsReview} [{string.Join("; ", result.Warnings)}]");
        return result;
    }
}
