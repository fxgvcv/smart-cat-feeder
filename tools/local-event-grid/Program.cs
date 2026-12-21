using LocalEventGrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton<IMqttEventForwarder, EventHubsForwarder>();
builder.Services.AddHostedService<MqttBrokerService>();

await builder.Build().RunAsync().ConfigureAwait(false);
