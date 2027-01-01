namespace Feeder.Infrastructure.Commands;

/// <summary>
/// Commands Function HTTP settings used by the MCP tare client.
/// </summary>
public sealed class CommandsTareClientOptions
{
    public const string DefaultBaseUrl = "http://127.0.0.1:7072";

    /// <summary>
    /// Base URL of the Commands Function, for example <c>http://127.0.0.1:7072</c>.
    /// </summary>
    public string BaseUrl { get; init; } = DefaultBaseUrl;

    /// <summary>
    /// Optional function key sent as <c>x-functions-key</c>. Empty locally. Never commit a key.
    /// </summary>
    public string? FunctionKey { get; init; }
}
