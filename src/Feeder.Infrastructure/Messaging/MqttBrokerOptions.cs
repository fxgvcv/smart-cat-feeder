namespace Feeder.Infrastructure.Messaging;

/// <summary>
/// MQTT broker settings for the Commands Function publisher.
/// </summary>
public sealed class MqttBrokerOptions
{
    public const string DefaultClientId = "feeder-commands";

    public required string Host { get; init; }

    public int Port { get; init; } = 1883;

    public string ClientId { get; init; } = DefaultClientId;

    public bool UseTls { get; init; }
}
