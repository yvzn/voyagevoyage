using VoyageOcr.Core.Pdf;

namespace VoyageOcr.Core.TrainReceipts;

/// <summary>PDF bytes -> text layer -> extraction. No OCR: SNCF Connect receipts are digital PDFs.</summary>
public sealed class TrainReceiptReader(TrainReceiptExtractor extractor)
{
    /// <exception cref="InvalidDataException">The bytes are not a readable PDF.</exception>
    public TrainReceiptResult Read(byte[] pdf, bool includeDebug = false) =>
        extractor.Extract(PdfTextReader.Read(pdf), includeDebug);
}
