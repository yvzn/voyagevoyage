using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VoyageVoyage.Server.Models;
using VoyageVoyage.Server.Services;
using Xunit;
using Journey = VoyageVoyage.Server.Services.TrainReceiptOcrCheckService.TrainJourneyOcrResult;
using TrainResult = VoyageVoyage.Server.Services.TrainReceiptOcrCheckService.TrainReceiptOcrResult;

namespace VoyageVoyage.Server.Tests.Services;

public class TrainReceiptOcrCheckServiceTests
{
    private const string OcrBaseUrl = "http://ocr.example/api";
    private const string OcrEndpoint = OcrBaseUrl + "/receipts/train";

    /// <summary>Two round trips in one order: 128.50 (Oct 15 / 16) and 76.00 (Oct 29 / 30), total 204.50.</summary>
    private const string TwoRoundTripsJson = """
        {"total":204.50,"journeys":[
          {"from":"Nantes","to":"Paris Montparnasse","departure":"2026-10-15T08:04:00","return":"2026-10-16T16:39:00","amount":128.50},
          {"from":"Nantes","to":"Paris Montparnasse","departure":"2026-10-29T08:04:00","return":"2026-10-30T16:19:00","amount":76.00}
        ],"needsReview":false,"warnings":[]}
        """;

    private static readonly TrainResult TwoRoundTrips = new(
        204.50m,
        [
            new Journey(new DateTime(2026, 10, 15, 8, 4, 0), new DateTime(2026, 10, 16, 16, 39, 0), 128.50m),
            new Journey(new DateTime(2026, 10, 29, 8, 4, 0), new DateTime(2026, 10, 30, 16, 19, 0), 76.00m),
        ],
        NeedsReview: false);

    private static Expense TrainExpense(int month, int day, decimal amount) => new()
    {
        Id = "expense-1",
        Category = ExpenseCategory.Train,
        Date = new DateOnly(2026, month, day),
        Amount = amount,
    };

    [Theory]
    [InlineData(10, 15, 128.50)] // first journey, outbound date
    [InlineData(10, 16, 128.50)] // first journey, return date
    [InlineData(10, 30, 76.00)]  // second journey, return date
    [InlineData(10, 15, 204.50)] // whole order, first date
    [InlineData(10, 29, 204.50)] // whole order, any journey date
    public void Compare_ReturnsNullWhenOneJourneyOrTheTotalMatches(int month, int day, decimal amount)
    {
        Assert.Null(TrainReceiptOcrCheckService.Compare(TrainExpense(month, day, amount), TwoRoundTrips));
    }

    [Fact]
    public void Compare_ReportsAmountOfJourneyMatchingTheDate()
    {
        var check = TrainReceiptOcrCheckService.Compare(TrainExpense(10, 29, 80m), TwoRoundTrips);

        Assert.NotNull(check);
        Assert.Equal(new ReceiptOcrMismatch(ReceiptOcrField.Amount, "80.00", "76.00"), Assert.Single(check.Mismatches));
    }

    [Fact]
    public void Compare_ReportsOutboundDateOfJourneyMatchingTheAmount()
    {
        var check = TrainReceiptOcrCheckService.Compare(TrainExpense(11, 2, 76m), TwoRoundTrips);

        Assert.NotNull(check);
        Assert.Equal(new ReceiptOcrMismatch(ReceiptOcrField.Date, "2026-11-02", "2026-10-29"), Assert.Single(check.Mismatches));
    }

    [Fact]
    public void Compare_DoesNotMixDateAndAmountOfDifferentJourneys()
    {
        // Date of the first journey, price of the second: no single journey matches.
        var check = TrainReceiptOcrCheckService.Compare(TrainExpense(10, 15, 76m), TwoRoundTrips);

        Assert.NotNull(check);
        Assert.Equal(new ReceiptOcrMismatch(ReceiptOcrField.Amount, "76.00", "128.50"), Assert.Single(check.Mismatches));
    }

    [Fact]
    public void Compare_ReportsFirstJourneyWhenNothingMatches()
    {
        var check = TrainReceiptOcrCheckService.Compare(TrainExpense(12, 1, 10m), TwoRoundTrips);

        Assert.NotNull(check);
        Assert.Collection(check.Mismatches,
            m => Assert.Equal(new ReceiptOcrMismatch(ReceiptOcrField.Date, "2026-12-01", "2026-10-15"), m),
            m => Assert.Equal(new ReceiptOcrMismatch(ReceiptOcrField.Amount, "10.00", "128.50"), m));
    }

    [Fact]
    public void Compare_IgnoresJourneyPricesWhenReceiptNeedsReview()
    {
        var needsReview = TwoRoundTrips with { NeedsReview = true };

        // Prices may be misattributed: only the dates (and the total) are checked.
        Assert.Null(TrainReceiptOcrCheckService.Compare(TrainExpense(10, 15, 76m), needsReview));

        var check = TrainReceiptOcrCheckService.Compare(TrainExpense(12, 1, 76m), needsReview);
        Assert.NotNull(check);
        Assert.Equal(new ReceiptOcrMismatch(ReceiptOcrField.Date, "2026-12-01", "2026-10-15"), Assert.Single(check.Mismatches));
    }

    [Fact]
    public void Compare_ChecksTotalOnlyWhenNoJourneyWasRead()
    {
        var totalOnly = new TrainResult(42m, [], NeedsReview: true);

        Assert.Null(TrainReceiptOcrCheckService.Compare(TrainExpense(1, 1, 42m), totalOnly));
        var check = TrainReceiptOcrCheckService.Compare(TrainExpense(1, 1, 40m), totalOnly);
        Assert.NotNull(check);
        Assert.Equal(new ReceiptOcrMismatch(ReceiptOcrField.Amount, "40.00", "42.00"), Assert.Single(check.Mismatches));
    }

    [Fact]
    public void Compare_ReturnsNullWhenNothingWasRead()
    {
        var scanned = new TrainResult(null, [], NeedsReview: true);

        Assert.Null(TrainReceiptOcrCheckService.Compare(TrainExpense(1, 1, 42m), scanned));
    }

    [Fact]
    public async Task CheckAsync_PostsPdfAndReportsMismatch()
    {
        var handler = new StubHandler(HttpStatusCode.OK, TwoRoundTripsJson);
        var service = CreateService(handler, functionKey: "secret");

        var check = await service.CheckAsync(TrainExpense(10, 29, 80m), CreateFile(), "application/pdf");

        Assert.NotNull(check);
        Assert.Equal(new ReceiptOcrMismatch(ReceiptOcrField.Amount, "80.00", "76.00"), Assert.Single(check.Mismatches));
        Assert.Equal(OcrEndpoint, handler.Request!.RequestUri!.ToString());
        Assert.Equal("application/pdf", handler.Request.Content!.Headers.ContentType!.MediaType);
        Assert.Equal("secret", handler.Request.Headers.GetValues("x-functions-key").Single());
    }

    [Fact]
    public async Task CheckAsync_ReturnsNullWhenOneJourneyMatches()
    {
        var handler = new StubHandler(HttpStatusCode.OK, TwoRoundTripsJson);

        var check = await CreateService(handler).CheckAsync(TrainExpense(10, 30, 76m), CreateFile(), "application/pdf");

        Assert.Null(check);
    }

    [Theory]
    [InlineData("", ExpenseCategory.Train, "application/pdf")] // OCR not configured
    [InlineData("$(ocrBaseUrl)", ExpenseCategory.Train, "application/pdf")] // undefined pipeline variable
    [InlineData(OcrBaseUrl, ExpenseCategory.Meal, "application/pdf")] // not a train
    [InlineData(OcrBaseUrl, ExpenseCategory.Train, "image/jpeg")] // only SNCF Connect PDFs are read
    public async Task CheckAsync_SkipsWhenNotApplicable(string url, ExpenseCategory category, string contentType)
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}");
        var expense = TrainExpense(10, 15, 1m);
        expense.Category = category;

        var check = await CreateService(handler, url: url).CheckAsync(expense, CreateFile(), contentType);

        Assert.Null(check);
        Assert.Null(handler.Request);
    }

    [Fact]
    public async Task CheckAsync_ReturnsNullWhenOcrFails()
    {
        var handler = new StubHandler(HttpStatusCode.BadRequest, """{"error":"Unreadable PDF"}""");

        var check = await CreateService(handler).CheckAsync(TrainExpense(10, 15, 1m), CreateFile(), "application/pdf");

        Assert.Null(check);
    }

    [Fact]
    public async Task CheckAsync_ReturnsNullWhenOcrIsUnreachable()
    {
        var handler = new StubHandler(new HttpRequestException("connection refused"));

        var check = await CreateService(handler).CheckAsync(TrainExpense(10, 15, 1m), CreateFile(), "application/pdf");

        Assert.Null(check);
    }

    private static TrainReceiptOcrCheckService CreateService(StubHandler handler, string url = OcrBaseUrl, string functionKey = "")
    {
        var options = Options.Create(new ReceiptOcrOptions { BaseUrl = url, FunctionKey = functionKey });
        return new TrainReceiptOcrCheckService(new HttpClient(handler), options, NullLogger<TrainReceiptOcrCheckService>.Instance);
    }

    private static IFormFile CreateFile()
    {
        var bytes = Encoding.UTF8.GetBytes("%PDF-1.7 fake");
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "receipt.pdf");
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
