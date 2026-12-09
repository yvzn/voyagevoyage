using VoyageOcr.Core.Pdf;

namespace VoyageOcr.Core.HotelReceipts;

/// <summary>PDF bytes -> text layer -> extraction. No OCR: hotel invoices and booking receipts are digital PDFs.</summary>
public sealed class HotelReceiptReader(HotelReceiptExtractor extractor)
{
    /// <exception cref="InvalidDataException">The bytes are not a readable PDF.</exception>
    public HotelReceiptResult Read(byte[] pdf, bool includeDebug = false) =>
        extractor.Extract(PdfTextReader.Read(pdf), includeDebug);
}
