# Feeder.Mcp.Tests

MCP tool logic and Streamable HTTP protocol tests.

- Tool tests call `get_device_status` with a fake `IDeviceStatusRepository`, `NSubstitute`, and `FakeTimeProvider`.
- Protocol tests host `Feeder.Mcp` with `WebApplicationFactory` and the MCP C# client over HTTP. They list tools and call `get_device_status`. SQL is not used.

Uses xUnit `Assert`.
