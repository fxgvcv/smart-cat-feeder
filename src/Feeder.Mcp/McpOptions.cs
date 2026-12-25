namespace Feeder.Mcp;

/// <summary>
/// MCP host settings bound from the <c>Mcp</c> configuration section.
/// </summary>
public sealed class McpOptions
{
    public const string SectionName = "Mcp";

    public const string DefaultDeviceIdFallback = "feeder-01";

    /// <summary>
    /// Device used when a tool call omits <c>device_id</c>.
    /// </summary>
    public string DefaultDeviceId { get; init; } = DefaultDeviceIdFallback;
}
