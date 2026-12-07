using Azure.Identity;
using Azure.Storage.Blobs;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();
builder.Services
    .AddApplicationInsightsTelemetryWorkerService()
    .ConfigureFunctionsApplicationInsights();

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

builder.Build().Run();
