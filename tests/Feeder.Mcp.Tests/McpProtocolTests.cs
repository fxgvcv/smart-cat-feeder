using System.Text.Json;
using Feeder.Application.Abstractions;
using Feeder.Domain.Entities;
using Feeder.Mcp.Tools;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using NSubstitute;

namespace Feeder.Mcp.Tests;

public sealed class McpProtocolTests : IClassFixture<McpProtocolTests.FeederMcpFactory>
{
    private readonly FeederMcpFactory _factory;

    public McpProtocolTests(FeederMcpFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Tools_list_exposes_get_device_status_as_read_only()
    {
        await using var session = await ConnectAsync();
        var tools = await session.Client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        var tool = Assert.Single(tools);
        Assert.Equal("get_device_status", tool.Name);
        Assert.Equal(DeviceStatusTools.ToolDescription, tool.Description);
        Assert.True(tool.ProtocolTool.Annotations?.ReadOnlyHint);

        var schema = tool.ProtocolTool.InputSchema;
        Assert.Equal("object", schema.GetProperty("type").GetString());
        Assert.True(schema.GetProperty("properties").TryGetProperty("device_id", out var deviceId));
        AssertDeviceIdSchemaType(deviceId.GetProperty("type"));
        if (schema.TryGetProperty("required", out var required))
        {
            Assert.DoesNotContain(
                required.EnumerateArray().Select(item => item.GetString()),
                name => name == "device_id");
        }
    }

    [Fact]
    public async Task Tools_call_returns_structured_online_status()
    {
        await using var session = await ConnectAsync();
        var result = await session.Client.CallToolAsync(
            "get_device_status",
            new Dictionary<string, object?> { ["device_id"] = "feeder-01" },
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotEqual(true, result.IsError);
        Assert.NotNull(result.StructuredContent);
        var structured = result.StructuredContent.Value;
        Assert.Equal("feeder-01", structured.GetProperty("device_id").GetString());
        Assert.Equal("online", structured.GetProperty("presence").GetString());
        Assert.Equal(JsonValueKind.Null, structured.GetProperty("reason").ValueKind);
        Assert.Equal("0.1.0+sim", structured.GetProperty("firmware").GetString());
        Assert.True(structured.GetProperty("is_simulator").GetBoolean());
        Assert.Equal(-61, structured.GetProperty("rssi_dbm").GetInt32());
        Assert.Equal(12, structured.GetProperty("uptime_seconds").GetInt32());
        Assert.Equal(30, structured.GetProperty("seconds_since_last_seen").GetInt32());
        Assert.Equal(600, structured.GetProperty("offline_after_seconds").GetInt32());
        Assert.Equal(
            "feeder-01 is online.",
            Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
    }

    [Fact]
    public async Task Request_with_foreign_Host_header_is_rejected()
    {
        var client = _factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, "/mcp");
        request.Headers.Host = "evil.example";
        request.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static void AssertDeviceIdSchemaType(JsonElement type)
    {
        if (type.ValueKind == JsonValueKind.String)
        {
            Assert.Equal("string", type.GetString());
            return;
        }

        Assert.Equal(JsonValueKind.Array, type.ValueKind);
        Assert.Contains("string", type.EnumerateArray().Select(item => item.GetString()));
    }

    private async Task<McpSession> ConnectAsync()
    {
        var http = _factory.CreateClient();
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(http.BaseAddress!, "/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp
            },
            http);
        var client = await McpClient.CreateAsync(
            transport,
            cancellationToken: TestContext.Current.CancellationToken);
        return new McpSession(http, client);
    }

    public sealed class FeederMcpFactory : WebApplicationFactory<Program>
    {
        internal static readonly DateTimeOffset Now = DateTimeOffset.Parse(
            "2026-12-21T12:00:00Z",
            null,
            System.Globalization.DateTimeStyles.RoundtripKind);

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            // Keep protocol tests off the Development listen URL (127.0.0.1:5080).
            builder.UseSetting("Urls", "http://127.0.0.1:0");
            builder.UseSetting(
                "ConnectionStrings:FeederSql",
                "Server=tcp:localhost,1433;Initial Catalog=feeder;Authentication=Active Directory Managed Identity;");
            builder.UseSetting("Mcp:DefaultDeviceId", "feeder-01");

            var statuses = Substitute.For<IDeviceStatusRepository>();
            statuses.GetAsync("feeder-01", Arg.Any<CancellationToken>())
                .Returns(new DeviceStatus(
                    "feeder-01",
                    Now.AddSeconds(-30),
                    IsLastWill: false,
                    Firmware: "0.1.0+sim",
                    UptimeSeconds: 12,
                    Rssi: -61,
                    CalibrationFactor: -7050.0m,
                    LastTareAt: Now.AddHours(-1),
                    TimeSynced: true,
                    DeviceTimestamp: Now.AddSeconds(-30)));

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IDeviceStatusRepository>();
                services.AddSingleton(statuses);
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now));
            });
        }
    }

    private sealed class McpSession : IAsyncDisposable
    {
        private readonly HttpClient _http;

        public McpSession(HttpClient http, McpClient client)
        {
            _http = http;
            Client = client;
        }

        public McpClient Client { get; }

        public async ValueTask DisposeAsync()
        {
            await Client.DisposeAsync().ConfigureAwait(false);
            _http.Dispose();
        }
    }
}
