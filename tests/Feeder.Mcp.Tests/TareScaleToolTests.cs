using System.Net;
using System.Text.Json;
using Feeder.Application.Abstractions;
using Feeder.Application.Commands;
using Feeder.Application.Queries;
using Feeder.Domain.Entities;
using Feeder.Domain.Services;
using Feeder.Infrastructure.Commands;
using Feeder.Mcp;
using Feeder.Mcp.Tools;
using Microsoft.Extensions.Time.Testing;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using NSubstitute;

namespace Feeder.Mcp.Tests;

public sealed class TareScaleToolTests
{
    private const string DeviceId = "feeder-01";
    private const string RequestId = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse(
        "2026-12-21T12:00:00Z",
        null,
        System.Globalization.DateTimeStyles.RoundtripKind);

    [Fact]
    public async Task Succeeded_tare_returns_structured_result()
    {
        var harness = new Harness();
        harness.SetOnline();
        harness.RequestsRepo.GetAsync(RequestId, Arg.Any<CancellationToken>())
            .Returns(Succeeded());

        var call = await harness.CallAsync();
        var result = Read(call);

        Assert.NotEqual(true, call.IsError);
        Assert.Equal(DeviceId, result.DeviceId);
        Assert.Equal(RequestId, result.RequestId);
        Assert.Equal("succeeded", result.Outcome);
        Assert.Null(result.ErrorCode);
        Assert.Equal(0, result.ElapsedSeconds);
        Assert.Null(result.Reason);
        Assert.Equal(
            $"feeder-01 tare succeeded in 0 s. request_id {RequestId}.",
            Text(call));
        var post = Assert.Single(harness.Handler.Requests);
        Assert.Equal(HttpMethod.Post, post.Method);
        Assert.Equal("http://127.0.0.1:7072/api/devices/feeder-01/tare", post.RequestUri?.ToString());
        Assert.False(post.Headers.Contains("x-functions-key"));
    }

    [Fact]
    public async Task Failed_tare_returns_the_error_code()
    {
        var harness = new Harness();
        harness.SetOnline();
        harness.RequestsRepo.GetAsync(RequestId, Arg.Any<CancellationToken>())
            .Returns(Failed("HX711_NOT_READY"));

        var call = await harness.CallAsync();
        var result = Read(call);

        Assert.Equal("failed", result.Outcome);
        Assert.Equal("HX711_NOT_READY", result.ErrorCode);
        Assert.Equal(RequestId, result.RequestId);
        Assert.Equal(
            $"feeder-01 tare failed with HX711_NOT_READY. request_id {RequestId}.",
            Text(call));
    }

    [Fact]
    public async Task No_response_after_the_configured_wait()
    {
        var harness = new Harness();
        harness.SetOnline();
        harness.RequestsRepo.GetAsync(RequestId, Arg.Any<CancellationToken>())
            .Returns(Pending());

        var call = await harness.CallAsync();
        var result = Read(call);

        Assert.Equal("no_response", result.Outcome);
        Assert.Equal(RequestId, result.RequestId);
        Assert.Null(result.ErrorCode);
        Assert.Equal(15, result.ElapsedSeconds);
        Assert.Contains(
            "The result may still arrive later and be recorded.",
            Text(call),
            StringComparison.Ordinal);
        Assert.Equal(
            $"feeder-01 tare had no response after 15 s. request_id {RequestId}. The result may still arrive later and be recorded.",
            Text(call));
        Assert.Single(harness.Handler.Requests);
    }

    [Fact]
    public async Task Offline_device_is_not_sent_and_does_not_call_http()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns(LastWill());

        var call = await harness.CallAsync();
        var result = Read(call);

        Assert.Equal("not_sent", result.Outcome);
        Assert.Null(result.RequestId);
        Assert.Contains("offline", result.Reason, StringComparison.Ordinal);
        Assert.Contains("clean MQTT sessions", result.Reason, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
        await harness.RequestsRepo.DidNotReceive()
            .GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        Assert.StartsWith("feeder-01 tare was not sent:", Text(call), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unknown_device_is_not_sent_and_does_not_call_http()
    {
        var harness = new Harness();
        harness.Statuses.GetAsync(DeviceId, Arg.Any<CancellationToken>())
            .Returns((DeviceStatus?)null);

        var result = Read(await harness.CallAsync());

        Assert.Equal("not_sent", result.Outcome);
        Assert.Contains("unknown", result.Reason, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    [Fact]
    public async Task Invalid_device_id_is_a_tool_error()
    {
        var harness = new Harness();

        var error = await Assert.ThrowsAsync<McpException>(
            () => harness.CallAsync("feeder-1"));

        Assert.Contains("feeder-NN", error.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
        await harness.Statuses.DidNotReceive()
            .GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Commands_Function_error_is_a_tool_error()
    {
        var harness = new Harness();
        harness.SetOnline();
        harness.Handler.Responder = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("publish failed")
        };

        var error = await Assert.ThrowsAsync<McpException>(() => harness.CallAsync());

        Assert.Contains("500", error.Message, StringComparison.Ordinal);
        Assert.Single(harness.Handler.Requests);
        await harness.RequestsRepo.DidNotReceive()
            .GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Function_key_is_sent_when_configured()
    {
        var harness = new Harness(functionKey: "local-test-key");
        harness.SetOnline();
        harness.RequestsRepo.GetAsync(RequestId, Arg.Any<CancellationToken>())
            .Returns(Succeeded());

        await harness.CallAsync();

        var post = Assert.Single(harness.Handler.Requests);
        Assert.True(post.Headers.TryGetValues("x-functions-key", out var values));
        Assert.Equal("local-test-key", Assert.Single(values));
    }

    [Fact]
    public async Task Pending_then_succeeded_uses_fake_time_between_polls()
    {
        var harness = new Harness();
        harness.SetOnline();
        harness.RequestsRepo.GetAsync(RequestId, Arg.Any<CancellationToken>())
            .Returns(Pending(), Succeeded());

        var result = Read(await harness.CallAsync());

        Assert.Equal("succeeded", result.Outcome);
        Assert.Equal(0.5, result.ElapsedSeconds);
        await harness.RequestsRepo.Received(2)
            .GetAsync(RequestId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Omitted_device_id_uses_the_configured_default()
    {
        var harness = new Harness(defaultDeviceId: "feeder-02");
        harness.Statuses.GetAsync("feeder-02", Arg.Any<CancellationToken>())
            .Returns(Online("feeder-02"));
        harness.Handler.Responder = _ => new HttpResponseMessage(HttpStatusCode.Accepted)
        {
            Content = new StringContent("""{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"}""")
        };
        harness.RequestsRepo.GetAsync(RequestId, Arg.Any<CancellationToken>())
            .Returns(new TareRequest(RequestId, "feeder-02", Now, TareRequestStatus.Succeeded, Now));

        var result = Read(await harness.CallAsync(deviceId: null));

        Assert.Equal("feeder-02", result.DeviceId);
        Assert.Equal("succeeded", result.Outcome);
        Assert.Equal(
            "http://127.0.0.1:7072/api/devices/feeder-02/tare",
            Assert.Single(harness.Handler.Requests).RequestUri?.ToString());
    }

    private static TareRequest Pending() =>
        new(RequestId, DeviceId, Now);

    private static TareRequest Succeeded() =>
        new(RequestId, DeviceId, Now, TareRequestStatus.Succeeded, Now);

    private static TareRequest Failed(string errorCode) =>
        new(RequestId, DeviceId, Now, TareRequestStatus.Failed, Now, errorCode);

    private static DeviceStatus Online(string deviceId = DeviceId) =>
        new(
            deviceId,
            Now.AddSeconds(-5),
            IsLastWill: false,
            Firmware: "0.1.0+sim",
            UptimeSeconds: 12,
            Rssi: -61,
            CalibrationFactor: -7050.0m,
            LastTareAt: Now.AddHours(-1),
            TimeSynced: true,
            DeviceTimestamp: Now.AddSeconds(-5));

    private static DeviceStatus LastWill() =>
        new(
            DeviceId,
            Now.AddSeconds(-8),
            IsLastWill: true,
            Firmware: "0.1.0+sim",
            UptimeSeconds: 12,
            Rssi: -61,
            CalibrationFactor: -7050.0m,
            LastTareAt: Now.AddHours(-1),
            TimeSynced: true,
            DeviceTimestamp: Now.AddSeconds(-8));

    private static TareScaleResultDto Read(CallToolResult call)
    {
        Assert.NotNull(call.StructuredContent);
        return call.StructuredContent.Value.Deserialize<TareScaleResultDto>()
            ?? throw new InvalidOperationException("Structured content was empty.");
    }

    private static string Text(CallToolResult call) =>
        Assert.IsType<TextContentBlock>(Assert.Single(call.Content)).Text;

    private sealed class Harness
    {
        public Harness(string defaultDeviceId = DeviceId, string? functionKey = null)
        {
            Clock = new FakeTimeProvider(Now);
            Handler = new FakeHttpMessageHandler();
            var http = new HttpClient(Handler)
            {
                BaseAddress = new Uri("http://127.0.0.1:7072/")
            };
            var commands = new HttpCommandsTareClient(
                http,
                new CommandsTareClientOptions { FunctionKey = functionKey });
            var tareScale = new TareScale(
                new GetDevicePresence(Statuses, Clock),
                new GetTareRequest(RequestsRepo),
                commands,
                Clock,
                new TareScaleOptions());
            Tools = new TareScaleTools(
                tareScale,
                new McpOptions { DefaultDeviceId = defaultDeviceId });
        }

        public IDeviceStatusRepository Statuses { get; } = Substitute.For<IDeviceStatusRepository>();

        public ITareRequestRepository RequestsRepo { get; } = Substitute.For<ITareRequestRepository>();

        public FakeHttpMessageHandler Handler { get; }

        public FakeTimeProvider Clock { get; }

        public TareScaleTools Tools { get; }

        public void SetOnline() =>
            Statuses.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(call => Online(call.Arg<string>()));

        public async Task<CallToolResult> CallAsync(string? deviceId = DeviceId)
        {
            var call = Tools.TareScaleAsync(deviceId, TestContext.Current.CancellationToken);
            await PumpFakeTimeAsync(call, Clock).ConfigureAwait(false);
            return await call.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Polling uses <see cref="Task.Delay(TimeSpan, TimeProvider, CancellationToken)"/>.
    /// Tests advance <see cref="FakeTimeProvider"/> instead of waiting on the wall clock.
    /// </summary>
    internal static async Task PumpFakeTimeAsync(Task call, FakeTimeProvider clock)
    {
        for (var i = 0; i < 200 && !call.IsCompleted; i++)
        {
            for (var spin = 0; spin < 50 && !call.IsCompleted; spin++)
            {
                await Task.Yield();
            }

            if (!call.IsCompleted)
            {
                clock.Advance(TimeSpan.FromMilliseconds(500));
            }
        }
    }
}
