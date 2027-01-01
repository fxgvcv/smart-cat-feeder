# Feeder.Mcp.Tests

MCP tool logic and Streamable HTTP protocol tests.

- Tool tests call `get_device_status`, `get_meals`, and `tare_scale` with fake repositories, `NSubstitute`, `FakeTimeProvider`, and a fake `HttpMessageHandler`.
- Protocol tests host `Feeder.Mcp` with `WebApplicationFactory` and the MCP C# client over HTTP. They list tools and call `get_device_status` and `get_meals`. SQL is not used.

Uses xUnit `Assert`.
