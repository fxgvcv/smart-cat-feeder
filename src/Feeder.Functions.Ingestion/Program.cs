using Azure.Monitor.OpenTelemetry.Exporter;
using Feeder.Application.Ingestion;
using Feeder.Functions.Ingestion;
using Feeder.Infrastructure;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Azure.Functions.Worker.OpenTelemetry;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry;

var builder = FunctionsApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("FeederSql");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "ConnectionStrings:FeederSql is required. In Azure it uses Authentication=Active Directory Managed Identity and no password.");
}

// Application has no DI helper; the entry registers the use case.
builder.Services.AddScoped<ProcessTelemetryBatch>();
builder.Services.AddSingleton<TelemetryEventMapper>();
builder.Services.AddScoped<TelemetryBatchProcessor>();
builder.Services.AddFeederInfrastructure(connectionString);

if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("APPLICATIONINSIGHTS_CONNECTION_STRING")))
{
    builder.Services.AddOpenTelemetry()
        .UseFunctionsWorkerDefaults()
        .UseAzureMonitorExporter();
}

builder.Build().Run();
