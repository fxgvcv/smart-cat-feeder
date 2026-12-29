using Feeder.Mcp;
using Feeder.Mcp.Tools;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment())
{
    builder.WebHost.UseUrls("http://127.0.0.1:5080");
}

builder.Services.AddMcpServices(builder.Configuration);
builder.Services
    .AddMcpServer()
    .WithHttpTransport()
    .WithTools<DeviceStatusTools>()
    .WithTools<MealTools>()
    .WithTools<TareScaleTools>();

var app = builder.Build();
app.MapMcp("/mcp");
app.Run();
