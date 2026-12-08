using UglyToad.PdfPig;

namespace VoyageOcr.Core.TrainReceipts;

/// <summary>Reads the text layer of a digital PDF (no OCR). Scanned PDFs yield no words.</summary>
public static class PdfTextReader
{
    /// <exception cref="InvalidDataException">The bytes are not a readable PDF.</exception>
    public static PdfText Read(byte[] pdf)
    {
        PdfDocument document;
        try
        {
            document = PdfDocument.Open(pdf);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw new InvalidDataException("Unreadable PDF", ex);
        }

        using (document)
        {
            var words = new List<PdfWord>();
            var widths = new Dictionary<int, double>();
            foreach (var page in document.GetPages())
            {
                widths[page.Number] = page.Width;
                foreach (var w in page.GetWords())
                {
                    var box = w.BoundingBox;
                    words.Add(new PdfWord(page.Number, box.Left, box.Bottom, box.Right, w.Text));
                }
            }

            return new PdfText(words, widths);
        }
    }
}
