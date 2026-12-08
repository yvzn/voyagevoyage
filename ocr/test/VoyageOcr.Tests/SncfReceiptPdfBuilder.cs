using System.Globalization;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;

namespace VoyageOcr.Tests;

/// <summary>
/// Builds synthetic SNCF Connect "Justificatif d'achat" PDFs that reproduce the real layout (word positions
/// measured on real receipts), with fake personal data. Real receipts are not committed: they hold the
/// traveller's name, booking references and card digits.
/// </summary>
internal sealed class SncfReceiptPdfBuilder
{
    public sealed record Leg(bool IsReturn, DateTime When);

    /// <param name="Amounts">Right-column prices drawn inside this trip's block (one per booking reference).</param>
    public sealed record Trip(string From, string To, IReadOnlyList<Leg> Legs, IReadOnlyList<decimal> Amounts);

    private const decimal FontSize = 9;
    private const double LeftX = 54.7;
    private const double AmountRight = 526.5;

    private readonly List<Trip> _trips = [];
    private decimal? _total;

    public SncfReceiptPdfBuilder RoundTrip(string from, string to, string outbound, string back, params decimal[] amounts) =>
        AddTrip(new Trip(from, to, [new Leg(false, Parse(outbound)), new Leg(true, Parse(back))], amounts));

    public SncfReceiptPdfBuilder OneWay(string from, string to, string outbound, params decimal[] amounts) =>
        AddTrip(new Trip(from, to, [new Leg(false, Parse(outbound))], amounts));

    public SncfReceiptPdfBuilder AddTrip(Trip trip)
    {
        _trips.Add(trip);
        return this;
    }

    /// <summary>Overrides the printed total (defaults to the sum of all amounts).</summary>
    public SncfReceiptPdfBuilder Total(decimal total)
    {
        _total = total;
        return this;
    }

    public byte[] Build()
    {
        var builder = new PdfDocumentBuilder();
        // TrueType fonts: the Standard 14 fonts have no "é", "à" or "€" glyph. Tests already need Windows (Tesseract).
        var fonts = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts));
        var font = builder.AddTrueTypeFont(File.ReadAllBytes(Path.Combine(fonts, "arial.ttf")));
        var bold = builder.AddTrueTypeFont(File.ReadAllBytes(Path.Combine(fonts, "arialbd.ttf")));
        var page = builder.AddPage(PageSize.A4);

        void Text(string text, double x, double y, PdfDocumentBuilder.AddedFont? f = null, decimal size = FontSize) =>
            page.AddText(text, size, new PdfPoint(x, y), f ?? font);

        void RightText(string text, double right, double y)
        {
            var width = page.MeasureText(text, FontSize, new PdfPoint(0, 0), font).Max(l => l.GlyphRectangle.Right);
            Text(text, right - width, y);
        }

        void Amount(decimal value, double y)
        {
            RightText(Format(value), AmountRight, y);
            Text("€", 529.0, y);
        }

        void Stations(string from, string to, double y, PdfDocumentBuilder.AddedFont f)
        {
            Text(from, LeftX, y, f);
            var right = page.MeasureText(from, FontSize, new PdfPoint(LeftX, y), f).Max(l => l.GlyphRectangle.Right);
            Text(to, right + 16.5, y, f); // the real PDF draws an arrow (not text) in this gap
        }

        var total = _total ?? _trips.SelectMany(t => t.Amounts).Sum();

        Text("Justificatif d'achat", 214.5, 772.9, bold, 18);
        Text("JEAN DUPONT", 49.5, 727.9, bold, 10);
        Text("Document édité le :", 451.9, 727.9);
        Text("01/01/2027", 492.2, 713.7);
        Text("N°0000000000-20270101", 435.6, 701.7);
        Text("Résumé de la commande", 228.9, 678.4, bold, 12);

        var y = 640.9;
        foreach (var trip in _trips)
        {
            Stations(trip.From, trip.To, y, font);
            y -= 18;
        }

        Text("Montant total (TTC) :", 392.4, y - 30);
        Amount(total, y - 30);

        y -= 80;
        Text("Détail des achats", 249.6, y, bold, 12);
        y -= 34;

        var reference = 0;
        foreach (var trip in _trips)
        {
            Stations(trip.From, trip.To, y, bold);
            var top = y;
            y -= 19.5;
            foreach (var leg in trip.Legs)
            {
                Text($"{(leg.IsReturn ? "Retour" : "Aller")} {leg.When:dd/MM/yyyy} à {leg.When:HH:mm:ss}", LeftX, y);
                Text("Voyageur 1 : JEAN DUPONT - Carte Avantage 30%", LeftX, y - 13.5);
                y -= 43.3;
            }

            // Prices hang off the bottom of the block, like the real receipt (on the return leg line).
            var amountY = Math.Min(top - 19.5, y + 40.3);
            foreach (var amount in trip.Amounts)
            {
                Amount(amount, amountY);
                RightText($"Réf: REF{++reference:000}", 534.0, amountY - 16.5);
                amountY -= 30;
                y = Math.Min(y, amountY + 10);
            }
            y -= 30;
        }

        Text("Tous les prix sont TTC.", 42.0, y);
        Text("Détail des transactions", 234.0, y - 40, bold, 12);
        Text("Date de transaction : 01/01/2027 à 10:00:00", 42.0, y - 60);
        Text("Numéro de carte : #######0000", LeftX, y - 75);
        Text("Montant de la transaction (TTC) :", 333.6, y - 90);
        Amount(total, y - 90);

        return builder.Build();
    }

    /// <summary>A PDF without any text layer, like a scan.</summary>
    public static byte[] Blank()
    {
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(PageSize.A4);
        page.DrawRectangle(new PdfPoint(50, 50), 100, 100);
        return builder.Build();
    }

    private static DateTime Parse(string text) => DateTime.ParseExact(text, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    private static string Format(decimal value) => value.ToString("0.00", CultureInfo.GetCultureInfo("fr-FR"));
}
