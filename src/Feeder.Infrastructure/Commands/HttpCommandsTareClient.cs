using System.Net;
using System.Text.Json;
using Feeder.Application.Abstractions;
using Feeder.Application.Commands;

namespace Feeder.Infrastructure.Commands;

/// <summary>
/// Calls the Commands Function <c>POST /api/devices/{id}/tare</c> and reads <c>request_id</c>.
/// </summary>
public sealed class HttpCommandsTareClient : ICommandsTareClient
{
    private readonly HttpClient _httpClient;
    private readonly CommandsTareClientOptions _options;

    public HttpCommandsTareClient(HttpClient httpClient, CommandsTareClientOptions options)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(options);
        _httpClient = httpClient;
        _options = options;
    }

    /// <inheritdoc />
    public async Task<string> RequestTareAsync(string deviceId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"api/devices/{Uri.EscapeDataString(deviceId)}/tare");
        if (!string.IsNullOrWhiteSpace(_options.FunctionKey))
        {
            request.Headers.TryAddWithoutValidation("x-functions-key", _options.FunctionKey);
        }

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new CommandsTareException("Commands Function request failed.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CommandsTareException("Commands Function request timed out.", ex);
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.Accepted)
            {
                throw new CommandsTareException(
                    $"Commands Function returned {(int)response.StatusCode} {response.StatusCode}.");
            }

            return ReadRequestId(body);
        }
    }

    private static string ReadRequestId(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("request_id", out var requestId)
                && requestId.ValueKind == JsonValueKind.String)
            {
                var value = requestId.GetString();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }
        }
        catch (JsonException ex)
        {
            throw new CommandsTareException("Commands Function returned a body that is not JSON.", ex);
        }

        throw new CommandsTareException("Commands Function response did not include request_id.");
    }
}
