using System.Net;
using Feeder.Application.Commands;
using Feeder.Infrastructure.Commands;

namespace Feeder.Infrastructure.Tests;

public sealed class HttpCommandsTareClientTests
{
    [Fact]
    public async Task Accepted_response_returns_request_id()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Accepted)
        {
            Content = new StringContent("""{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"}""")
        });
        var client = Create(handler);

        var requestId = await client.RequestTareAsync(
            "feeder-01",
            TestContext.Current.CancellationToken);

        Assert.Equal("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", requestId);
        Assert.Equal(
            "http://127.0.0.1:7072/api/devices/feeder-01/tare",
            handler.LastRequest?.RequestUri?.ToString());
        Assert.False(handler.LastRequest!.Headers.Contains("x-functions-key"));
    }

    [Fact]
    public async Task Function_key_header_is_sent_when_configured()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Accepted)
        {
            Content = new StringContent("""{"request_id":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"}""")
        });
        var client = Create(handler, functionKey: "secret-key");

        await client.RequestTareAsync("feeder-01", TestContext.Current.CancellationToken);

        Assert.True(handler.LastRequest!.Headers.TryGetValues("x-functions-key", out var values));
        Assert.Equal("secret-key", Assert.Single(values));
    }

    [Fact]
    public async Task Non_accepted_status_throws()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("""{"error":"device_id must match feeder-NN."}""")
        });
        var client = Create(handler);

        var error = await Assert.ThrowsAsync<CommandsTareException>(
            () => client.RequestTareAsync("feeder-01", TestContext.Current.CancellationToken));

        Assert.Contains("400", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Missing_request_id_throws()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Accepted)
        {
            Content = new StringContent("{}")
        });
        var client = Create(handler);

        var error = await Assert.ThrowsAsync<CommandsTareException>(
            () => client.RequestTareAsync("feeder-01", TestContext.Current.CancellationToken));

        Assert.Contains("request_id", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Invalid_json_throws()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Accepted)
        {
            Content = new StringContent("not-json")
        });
        var client = Create(handler);

        var error = await Assert.ThrowsAsync<CommandsTareException>(
            () => client.RequestTareAsync("feeder-01", TestContext.Current.CancellationToken));

        Assert.Contains("JSON", error.Message, StringComparison.Ordinal);
    }

    private static HttpCommandsTareClient Create(StubHandler handler, string? functionKey = null) =>
        new(
            new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:7072/") },
            new CommandsTareClientOptions { FunctionKey = functionKey });

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(_responder(request));
        }
    }
}
