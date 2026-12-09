using VoyageOcr.Core;
using VoyageOcr.Core.MealReceipts;
using VoyageOcr.Core.Ocr;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();

builder.Services
    .AddApplicationInsightsTelemetryWorkerService()
    .ConfigureFunctionsApplicationInsights();

builder.Services.AddMealReceiptOcr();
builder.Services.AddTrainReceiptPdf();
builder.Services.AddHotelReceiptPdf();
builder.Services.Configure<TesseractOcrOptions>(builder.Configuration.GetSection("Tesseract"));
builder.Services.Configure<MealReceiptOptions>(builder.Configuration.GetSection("MealReceipt"));

builder.Build().Run();
