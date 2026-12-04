using Azure.Identity;
using Azure.Storage.Blobs;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VoyageVoyage.Server.Data;
using VoyageVoyage.Server.Services;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();
builder.Services
    .AddApplicationInsightsTelemetryWorkerService()
    .ConfigureFunctionsApplicationInsights();

var postgresConnectionString = builder.Configuration["ConnectionStrings:PostgresDb"]
    ?? builder.Configuration["PostgresDb:ConnectionString"];
if (string.IsNullOrWhiteSpace(postgresConnectionString))
    throw new InvalidOperationException("PostgreSQL connection string 'PostgresDb' is not configured.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(postgresConnectionString));

var storageConnectionString = builder.Configuration["ConnectionStrings:AzureStorage"];
if (!string.IsNullOrWhiteSpace(storageConnectionString))
{
    builder.Services.AddSingleton(new BlobServiceClient(storageConnectionString));
}
else
{
    var serviceUri = builder.Configuration["AzureStorage:ServiceUri"];
    if (string.IsNullOrWhiteSpace(serviceUri))
        throw new InvalidOperationException("Azure Storage connection string or managed identity service URI is not configured.");

    builder.Services.AddSingleton(new BlobServiceClient(new Uri(serviceUri), new DefaultAzureCredential()));
}

builder.Services.AddScoped<ICalendarExportService, AzureBlobCalendarExportService>();
builder.Build().Run();
