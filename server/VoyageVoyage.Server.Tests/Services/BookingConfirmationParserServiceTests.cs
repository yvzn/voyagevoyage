using System.Text;
using VoyageVoyage.Server.Models;
using VoyageVoyage.Server.Services;
using Xunit;

namespace VoyageVoyage.Server.Tests.Services;

public class BookingConfirmationParserServiceTests
{
    private const string SncfIcs = """
        BEGIN:VCALENDAR
        VERSION:2.0
        BEGIN:VEVENT
        UID:A
        SUMMARY:Nantes - Paris Montparnasse
        DTSTART:20270204T080400
        DTEND:20270204T102200
        DESCRIPTION:Votre voyage\n1 Voyageur\n\n    Nantes -> Paris Montparnasse\n    Départ le jeudi 4 févr., 08:04\n    TGV INOUI 8864\n\n\nRéférences : YF8RQR - RAZAFINDRAMANANA
        LOCATION:Nantes
        END:VEVENT
        BEGIN:VEVENT
        UID:B
        SUMMARY:Paris Montparnasse - Nantes
        DTSTART:20270205T161600
        DTEND:20270205T182300
        DESCRIPTION:Votre voyage\n\n    Paris Montparnasse -> Nantes\n    TGV INOUI 8813
        LOCATION:Paris Montparnasse
        END:VEVENT
        END:VCALENDAR
        """;

    [Fact]
    public async Task ParseIcs_SncfConnect_ReadsStationsFromDescription()
    {
        var result = await Parse(SncfIcs);

        Assert.Equal("Nantes", result.Departure);
        Assert.Equal("Paris Montparnasse", result.Arrival);
    }

    [Fact]
    public async Task ParseIcs_FloatingTimes_AreKeptAsWallClockWithoutOffset()
    {
        var result = await Parse(SncfIcs);

        Assert.Equal(new DateTime(2027, 2, 4, 8, 4, 0), result.DepartureDateTime);
        Assert.Equal(new DateTime(2027, 2, 5, 16, 16, 0), result.ReturnDateTime);
        Assert.Equal(DateTimeKind.Unspecified, result.DepartureDateTime!.Value.Kind);
        Assert.Equal(new DateOnly(2027, 2, 4), result.StartDate);
        Assert.Equal(new DateOnly(2027, 2, 5), result.EndDate);
    }

    [Fact]
    public async Task ParseIcs_UtcTime_KeepsUtc()
    {
        var result = await Parse(SncfIcs.Replace("20270204T080400", "20270204T080400Z"));

        Assert.Equal(new DateTime(2027, 2, 4, 8, 4, 0, DateTimeKind.Utc), result.DepartureDateTime);
        Assert.Equal(DateTimeKind.Utc, result.DepartureDateTime!.Value.Kind);
    }

    // Text as extracted by PdfPig (ParsePdfText takes extracted text directly) from an Expedia.fr hotel confirmation (2026 layout).
    [Fact]
    public async Task ParsePdf_ExpediaFr_ReadsHotelNameAddressAndDates()
    {
        var result = await ParsePdf(
            "Séjour à Paris 18 févr. 2027 - 19 févr. 2027 Grand Hotel Lafayette Voyage Expedia : 72081718877754",
            "Détails de la réservation Hébergement réservé Arrivée Départ jeu. 18 févr. ven. 19 févr. 15 h 00 12 h 00",
            "Consignes d’arrivée et instructions supplémentaires Arrivées à partir de 15 h 00",
            "Emplacement 6 Rue Buffault, Paris, 75009 France Détails sur la chambre Chambre Simple",
            "L’hébergement Grand Hotel Lafayette facture les frais d’annulation et de modification suivants.");

        Assert.Equal(BookingConfirmationType.Hotel, result.DetectedType);
        Assert.Equal("Grand Hotel Lafayette", result.HotelName);
        Assert.Equal(new DateOnly(2027, 2, 18), result.CheckInDate);
        Assert.Equal(new DateOnly(2027, 2, 19), result.CheckOutDate);
        Assert.Equal("72081718877754", result.Reference);
    }

    [Fact]
    public async Task ParsePdf_ExpediaFr_ReadsTotalPrice()
    {
        var result = await ParsePdf(
            "Informations de paiement Prix de la chambre jeu. 18 févr. 123,26 € Taxes et frais 12,33 € Taxe locale 8,45 €",
            "À payer à l’hébergement Total 144,04 € Montant payé 135,59 € [Visa 1260] À payer sur place 8,45 €");

        Assert.Equal(144.04m, result.Price);
    }

    [Fact]
    public async Task ParsePdf_NoTotalLabel_FallsBackToFirstFullAmount()
    {
        var result = await ParsePdf("Voyage Hotels.com : 72072562203942 hôtel chambre Prix 123,26 € Taxes 12,33 €");

        Assert.Equal(123.26m, result.Price);
    }

    // Older Hotels.com layout must keep working (name right after "Détails de la réservation").
    [Fact]
    public async Task ParsePdf_HotelsComLayout_StillReadsNameAndDates()
    {
        var result = await ParsePdf(
            "Voyage Hotels.com : 72072562203942 Détails de la réservation Hotel Du Lac 12 Rue des Fleurs, Annecy, 74000 France",
            "Date d'arrivée : 4 juin 2026 Date de départ : 5 juin 2026 hôtel chambre");

        Assert.Equal("Hotel Du Lac", result.HotelName);
        Assert.Equal(new DateOnly(2026, 6, 4), result.CheckInDate);
        Assert.Equal(new DateOnly(2026, 6, 5), result.CheckOutDate);
    }

    private static Task<ParsedBookingConfirmation> ParsePdf(params string[] lines) =>
        Task.FromResult(BookingConfirmationParserService.ParsePdfText(string.Join(" ", lines)));

    private static async Task<ParsedBookingConfirmation> Parse(string ics)
    {
        var service = new BookingConfirmationParserService();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(ics.ReplaceLineEndings("\r\n")));
        return await service.ParseAsync(stream, "text/calendar", "t.ics");
    }
}
