using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VoyageVoyage.Server.Models;
using VoyageVoyage.Server.Services;
using Xunit;
using HotelResult = VoyageVoyage.Server.Services.HotelReceiptOcrCheckService.HotelReceiptOcrResult;

namespace VoyageVoyage.Server.Tests.Services;

public class HotelReceiptOcrCheckServiceTests
{
    private const string OcrBaseUrl = "http://ocr.example/api";
    private const string OcrEndpoint = OcrBaseUrl + "/receipts/hotel";

    /// <summary>One night, Oct 15 to 16, 161.91 incl. taxes.</summary>
    private const string OneNightJson = """
        {"checkIn":"2026-10-15","checkOut":"2026-10-16","total":161.91,"needsReview":false,"warnings":[]}
        """;

    private static readonly HotelResult OneNight = new(new DateOnly(2026, 10, 15), new DateOnly(2026, 10, 16), 161.91m, NeedsReview: false);

    /// <summary>Three nights, Oct 15 to 18, 450.00.</summary>
    private static readonly HotelResult ThreeNights = new(new DateOnly(2026, 10, 15), new DateOnly(2026, 10, 18), 450.00m, NeedsReview: false);

    private static Expense HotelExpense(int month, int day, decimal amount) => new()
    {
        Id = "expense-1",
        Category = ExpenseCategory.Hotel,
        Date = new DateOnly(2026, month, day),
        Amount = amount,
    };

    [Theory]
    [InlineData(10, 15)] // check-in
    [InlineData(10, 16)] // night in between
    [InlineData(10, 18)] // check-out (invoice date)
    public void Compare_ReturnsNullWhenDateIsWithinTheStayAndAmountIsTheTotal(int month, int day)
    {
        Assert.Null(HotelReceiptOcrCheckService.Compare(HotelExpense(month, day, 450m), ThreeNights));
    }

    [Theory]
    [InlineData(10, 14)] // day before check-in
    [InlineData(10, 19)] // day after check-out
    public void Compare_ReportsCheckInWhenDateIsOutsideTheStay(int month, int day)
    {
        var check = HotelReceiptOcrCheckService.Compare(HotelExpense(month, day, 450m), ThreeNights);

        Assert.NotNull(check);
        Assert.Equal(
            new ReceiptOcrMismatch(ReceiptOcrField.Date, $"2026-{month:00}-{day:00}", "2026-10-15"),
            Assert.Single(check.Mismatches));
    }

    [Fact]
    public void Compare_ReportsAmountDifferentFromTheTotal()
    {
        var check = HotelReceiptOcrCheckService.Compare(HotelExpense(10, 15, 154.11m), OneNight);

        Assert.NotNull(check);
        Assert.Equal(new ReceiptOcrMismatch(ReceiptOcrField.Amount, "154.11", "161.91"), Assert.Single(check.Mismatches));
    }

    [Fact]
    public void Compare_ReportsBothDifferences()
    {
        var check = HotelReceiptOcrCheckService.Compare(HotelExpense(12, 1, 10m), OneNight);

        Assert.NotNull(check);
        Assert.Collection(check.Mismatches,
            m => Assert.Equal(new ReceiptOcrMismatch(ReceiptOcrField.Date, "2026-12-01", "2026-10-15"), m),
            m => Assert.Equal(new ReceiptOcrMismatch(ReceiptOcrField.Amount, "10.00", "161.91"), m));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public void Compare_IgnoresTotalThatWasNotRead(int? total)
    {
        var noTotal = OneNight with { Total = total, NeedsReview = true };

        Assert.Null(HotelReceiptOcrCheckService.Compare(HotelExpense(10, 15, 42m), noTotal));
    }

    [Fact]
    public void Compare_IgnoresDateWhenCheckInWasNotRead()
    {
        var noDates = new HotelResult(null, null, 161.91m, NeedsReview: true);

        Assert.Null(HotelReceiptOcrCheckService.Compare(HotelExpense(1, 1, 161.91m), noDates));
    }

    [Theory]
    [InlineData(null)]  // check-out missing
    [InlineData(10)]    // check-out before check-in: inconsistent reading
    public void Compare_AcceptsOnlyCheckInWithoutAValidCheckOut(int? checkOutDay)
    {
        var result = ThreeNights with
        {
            CheckOut = checkOutDay is { } d ? new DateOnly(2026, 10, d) : null,
            NeedsReview = true,
        };

        Assert.Null(HotelReceiptOcrCheckService.Compare(HotelExpense(10, 15, 450m), result));
        var check = HotelReceiptOcrCheckService.Compare(HotelExpense(10, 16, 450m), result);
        Assert.NotNull(check);
        Assert.Equal(new ReceiptOcrMismatch(ReceiptOcrField.Date, "2026-10-16", "2026-10-15"), Assert.Single(check.Mismatches));
    }

    [Fact]
    public async Task CheckAsync_PostsPdfAndReportsMismatch()
    {
        var handler = new StubHandler(HttpStatusCode.OK, OneNightJson);
        var service = CreateService(handler, functionKey: "secret");

        var check = await service.CheckAsync(HotelExpense(10, 15, 150m), CreateFile(), "application/pdf");

        Assert.NotNull(check);
        Assert.Equal(new ReceiptOcrMismatch(ReceiptOcrField.Amount, "150.00", "161.91"), Assert.Single(check.Mismatches));
        Assert.Equal(OcrEndpoint, handler.Request!.RequestUri!.ToString());
        Assert.Equal("application/pdf", handler.Request.Content!.Headers.ContentType!.MediaType);
        Assert.Equal("secret", handler.Request.Headers.GetValues("x-functions-key").Single());
    }

    [Fact]
    public async Task CheckAsync_ReturnsNullWhenReceiptMatches()
    {
        var handler = new StubHandler(HttpStatusCode.OK, OneNightJson);

        var check = await CreateService(handler).CheckAsync(HotelExpense(10, 16, 161.91m), CreateFile(), "application/pdf");

        Assert.Null(check);
    }

    [Theory]
    [InlineData("", ExpenseCategory.Hotel, "application/pdf")] // OCR not configured
    [InlineData("$(ocrBaseUrl)", ExpenseCategory.Hotel, "application/pdf")] // undefined pipeline variable
    [InlineData(OcrBaseUrl, ExpenseCategory.Train, "application/pdf")] // not a hotel
    [InlineData(OcrBaseUrl, ExpenseCategory.Hotel, "image/jpeg")] // only PDFs are read
    public async Task CheckAsync_SkipsWhenNotApplicable(string url, ExpenseCategory category, string contentType)
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}");
        var expense = HotelExpense(10, 15, 1m);
        expense.Category = category;

        var check = await CreateService(handler, url: url).CheckAsync(expense, CreateFile(), contentType);

        Assert.Null(check);
        Assert.Null(handler.Request);
    }

    [Fact]
    public async Task CheckAsync_ReturnsNullWhenOcrFails()
    {
        var handler = new StubHandler(HttpStatusCode.InternalServerError, """{"error":"boom"}""");

        var check = await CreateService(handler).CheckAsync(HotelExpense(10, 15, 1m), CreateFile(), "application/pdf");

        Assert.Null(check);
    }

    [Fact]
    public async Task CheckAsync_ReturnsNullWhenOcrIsUnreachable()
    {
        var handler = new StubHandler(new HttpRequestException("connection refused"));

        var check = await CreateService(handler).CheckAsync(HotelExpense(10, 15, 1m), CreateFile(), "application/pdf");

        Assert.Null(check);
    }

    private static HotelReceiptOcrCheckService CreateService(StubHandler handler, string url = OcrBaseUrl, string functionKey = "")
    {
        var options = Options.Create(new ReceiptOcrOptions { BaseUrl = url, FunctionKey = functionKey });
        return new HotelReceiptOcrCheckService(new HttpClient(handler), options, NullLogger<HotelReceiptOcrCheckService>.Instance);
    }

    private static IFormFile CreateFile()
    {
        var bytes = Encoding.UTF8.GetBytes("%PDF-1.7 fake");
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "invoice.pdf");
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode statusCode;
        private readonly string body = string.Empty;
        private readonly Exception? exception;

        public StubHandler(HttpStatusCode statusCode, string body)
        {
            this.statusCode = statusCode;
            this.body = body;
        }

        public StubHandler(Exception exception) => this.exception = exception;

        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            if (exception is not null)
                throw exception;
            return Task.FromResult(new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }
}
