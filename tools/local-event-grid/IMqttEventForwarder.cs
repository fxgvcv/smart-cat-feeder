namespace LocalEventGrid;

/// <summary>
/// Forwards an accepted MQTT publish as a CloudEvent.
/// </summary>
internal interface IMqttEventForwarder
{
    Task SendAsync(string cloudEventJson, string partitionKey, CancellationToken cancellationToken);
}
