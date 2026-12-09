using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using VoyageVoyage.Server.Models;
using VoyageVoyage.Server.Services;
using Xunit;

namespace VoyageVoyage.Server.Tests.Services;

public class MealReceiptOcrCheckServiceTests
{
    private const string OcrBaseUrl = "http://ocr.example/api";
    private const string OcrEndpoint = OcrBaseUrl + "/receipts/meal";

    private static readonly Expense MealExpense = new()
    {
        Id = "expense-1",
        Category = ExpenseCategory.Meal,
        Date = new DateOnly(2026, 11, 12),
        Amount = 24.50m,
    };

    [Fact]
    public async Task CheckAsync_ReportsHighConfidenceAmountMismatch()
    {
        var handler = new StubHandler(HttpStatusCode.OK,
            """{"date":"2026-11-12","amount":42.50,"dateConfidence":0.95,"amountConfidence":0.9,"needsReview":false,"warnings":[]}""");
        var service = CreateService(handler, functionKey: "secret");

        var check = await service.CheckAsync(MealExpense, CreateFile(), "image/jpeg");

        Assert.NotNull(check);
        var mismatch = Assert.Single(check.Mismatches);
        Assert.Equal(ReceiptOcrField.Amount, mismatch.Field);
        Assert.Equal("24.50", mismatch.ExpenseValue);
        Assert.Equal("42.50", mismatch.ReceiptValue);

        Assert.Equal(OcrEndpoint, handler.Request!.RequestUri!.ToString());
        Assert.Equal("image/jpeg", handler.Request.Content!.Headers.ContentType!.MediaType);
        Assert.Equal("secret", handler.Request.Headers.GetValues("x-functions-key").Single());
    }

    [Theory]
    [InlineData(95, false)] // user wants very reliable reads only: 0.9 is not enough
    [InlineData(85, true)]
    public async Task CheckAsync_UsesUserConfidenceThreshold(int thresholdPercent, bool expectMismatch)
    {
        var handler = new StubHandler(HttpStatusCode.OK,
            """{"date":"2026-11-12","amount":42.50,"dateConfidence":0.9,"amountConfidence":0.9}""");
        var constraints = new TravelConstraints { OcrConfidenceThresholdPercent = thresholdPercent };

        var check = await CreateService(handler, constraints: constraints).CheckAsync(MealExpense, CreateFile(), "image/jpeg");

        Assert.Equal(expectMismatch, check is not null);
    }

    [Fact]
    public async Task CheckAsync_ReturnsNullWhenValuesMatch()
    {
        var handler = new StubHandler(HttpStatusCode.OK,
            """{"date":"2026-11-12","amount":24.5,"dateConfidence":0.95,"amountConfidence":0.95}""");

        var check = await CreateService(handler).CheckAsync(MealExpense, CreateFile(), "image/png");

        Assert.Null(check);
    }

    [Theory]
    [InlineData("", ExpenseCategory.Meal, "image/jpeg")] // OCR not configured
    [InlineData("$(ocrBaseUrl)", ExpenseCategory.Meal, "image/jpeg")] // undefined pipeline variable
    [InlineData(OcrBaseUrl, ExpenseCategory.Hotel, "image/jpeg")] // not a meal
    [InlineData(OcrBaseUrl, ExpenseCategory.Meal, "application/pdf")] // OCR reads images only
    public async Task CheckAsync_SkipsOcrWhenNotApplicable(string url, ExpenseCategory category, string contentType)
    {
        var handler = new StubHandler(HttpStatusCode.OK, "{}");
        var expense = new Expense { Id = "e", Category = category, Date = MealExpense.Date, Amount = MealExpense.Amount };

        var check = await CreateService(handler, url: url).CheckAsync(expense, CreateFile(), contentType);

        Assert.Null(check);
        Assert.Null(handler.Request);
    }

    [Fact]
    public async Task CheckAsync_ReturnsNullWhenOcrFails()
    {
        var handler = new StubHandler(HttpStatusCode.InternalServerError, """{"error":"boom"}""");

        var check = await CreateService(handler).CheckAsync(MealExpense, CreateFile(), "image/jpeg");

        Assert.Null(check);
    }

    [Fact]
    public async Task CheckAsync_ReturnsNullWhenOcrIsUnreachable()
    {
        var handler = new StubHandler(new HttpRequestException("connection refused"));

        var check = await CreateService(handler).CheckAsync(MealExpense, CreateFile(), "image/jpeg");

        Assert.Null(check);
    }

    [Fact]
    public void Compare_IgnoresLowConfidenceAndMissingValues()
    {
        var lowConfidence = new MealReceiptOcrCheckService.MealReceiptOcrResult(
            new DateOnly(2026, 1, 1), 99m, DateConfidence: 0.79, AmountConfidence: 0.5);
        var missing = new MealReceiptOcrCheckService.MealReceiptOcrResult(null, null, 1, 1);

        Assert.Null(MealReceiptOcrCheckService.Compare(MealExpense, lowConfidence, 0.8));
        Assert.Null(MealReceiptOcrCheckService.Compare(MealExpense, missing, 0.8));
    }

    [Fact]
    public void Compare_ReportsDateAndAmountMismatches()
    {
        var ocr = new MealReceiptOcrCheckService.MealReceiptOcrResult(
            new DateOnly(2026, 11, 13), 24.40m, DateConfidence: 0.8, AmountConfidence: 0.8);

        var check = MealReceiptOcrCheckService.Compare(MealExpense, ocr, 0.8);

        Assert.NotNull(check);
        Assert.Collection(check.Mismatches,
            m => Assert.Equal(new ReceiptOcrMismatch(ReceiptOcrField.Date, "2026-11-12", "2026-11-13"), m),
            m => Assert.Equal(new ReceiptOcrMismatch(ReceiptOcrField.Amount, "24.50", "24.40"), m));
    }

    private static MealReceiptOcrCheckService CreateService(
        StubHandler handler, string url = OcrBaseUrl, string functionKey = "", TravelConstraints? constraints = null)
    {
        var options = Options.Create(new ReceiptOcrOptions { BaseUrl = url, FunctionKey = functionKey });
        var constraintsService = Substitute.For<ITravelConstraintsService>();
        constraintsService.GetAsync().Returns(constraints);
        return new MealReceiptOcrCheckService(
            new HttpClient(handler), options, constraintsService, NullLogger<MealReceiptOcrCheckService>.Instance);
    }

    private static IFormFile CreateFile()
    {
        var bytes = Encoding.UTF8.GetBytes("fake image");
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "receipt.jpg");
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
