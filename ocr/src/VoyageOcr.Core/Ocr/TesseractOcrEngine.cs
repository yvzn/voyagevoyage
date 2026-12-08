using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Tesseract;

namespace VoyageOcr.Core.Ocr;

/// <summary>
/// Local OCR with Tesseract (LSTM) + Leptonica preprocessing.
/// <see cref="TesseractEngine"/> is not thread-safe and costs ~100-300 ms to load,
/// so engines are pooled and reused across requests.
/// </summary>
public sealed class TesseractOcrEngine : IOcrEngine, IDisposable
{
    private readonly TesseractOcrOptions _options;
    private readonly ConcurrentBag<TesseractEngine> _pool = [];

    public TesseractOcrEngine(IOptions<TesseractOcrOptions> options)
    {
        _options = options.Value;
        var model = Path.Combine(_options.TessdataPath, _options.Language + ".traineddata");
        if (!File.Exists(model))
            throw new FileNotFoundException($"Tesseract model not found: {model}", model);
    }

    public Task<OcrResult> RecognizeAsync(byte[] image, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        // Tesseract is CPU-bound and synchronous.
        return Task.Run(() => Recognize(image), cancellationToken);
    }

    private OcrResult Recognize(byte[] image)
    {
        using var original = Pix.LoadFromMemory(image);
        using var prepared = Preprocess(original);

        var engine = Rent();
        try
        {
            // SingleBlock keeps receipt rows together ("Total TTC ... 15,00€" stays on one line)
            // instead of splitting label and amount columns into separate blocks.
            using var page = engine.Process(prepared, PageSegMode.SingleBlock);
            return ReadLines(page);
        }
        finally
        {
            _pool.Add(engine);
        }
    }

    private Pix Preprocess(Pix source)
    {
        var current = source.Clone();
        try
        {
            if (current.Depth == 32)
                Replace(ref current, current.ConvertRGBToGray());

            var scale = _options.TargetWidth <= 0 ? 1f : Math.Min(_options.MaxScale, (float)_options.TargetWidth / current.Width);
            if (scale > 1.05f)
                Replace(ref current, current.Scale(scale, scale));

            if (_options.Binarize && current.Depth == 8)
                Replace(ref current, current.BinarizeSauvola(whsize: 25, factor: 0.35f, addborder: true));

            if (_options.Deskew && current.Depth == 1)
                Replace(ref current, current.Deskew(out _));

            return current;
        }
        catch
        {
            current.Dispose();
            throw;
        }
    }

    private static void Replace(ref Pix current, Pix next)
    {
        if (ReferenceEquals(current, next)) return;
        current.Dispose();
        current = next;
    }

    private static OcrResult ReadLines(Page page)
    {
        var lines = new List<OcrLine>();
        var words = new List<(string Text, int Height, float Confidence)>();

        using var it = page.GetIterator();
        it.Begin();
        do
        {
            if (it.IsAtBeginningOf(PageIteratorLevel.TextLine))
                Flush(lines, words);

            var text = it.GetText(PageIteratorLevel.Word)?.Trim();
            if (string.IsNullOrEmpty(text)) continue;

            var height = it.TryGetBoundingBox(PageIteratorLevel.Word, out var box) ? box.Height : 0;
            words.Add((text, height, it.GetConfidence(PageIteratorLevel.Word)));
        }
        while (it.Next(PageIteratorLevel.Word));
        Flush(lines, words);

        return new OcrResult(lines, page.GetMeanConfidence() * 100f);
    }

    private static void Flush(List<OcrLine> lines, List<(string Text, int Height, float Confidence)> words)
    {
        if (words.Count == 0) return;
        var heights = words.Select(w => w.Height).Order().ToArray();
        lines.Add(new OcrLine(
            string.Join(' ', words.Select(w => w.Text)),
            heights[heights.Length / 2],
            words.Average(w => w.Confidence)));
        words.Clear();
    }

    private TesseractEngine Rent()
    {
        if (_pool.TryTake(out var engine)) return engine;
        engine = new TesseractEngine(_options.TessdataPath, _options.Language, EngineMode.LstmOnly);
        engine.SetVariable("preserve_interword_spaces", "1");
        engine.SetVariable("user_defined_dpi", "300");
        return engine;
    }

    public void Dispose()
    {
        while (_pool.TryTake(out var engine)) engine.Dispose();
    }
}
