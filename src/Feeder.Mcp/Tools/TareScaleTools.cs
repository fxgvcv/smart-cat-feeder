using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using Feeder.Application.Commands;
using Feeder.Domain.ValueObjects;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Feeder.Mcp.Tools;

/// <summary>
/// Destructive MCP tool that tares the scale through Application <see cref="TareScale"/>.
/// </summary>
[McpServerToolType]
public sealed class TareScaleTools
{
    internal const string ToolDescription =
        "Zeroes the cat feeder scale (tare). " +
        "Use this only when the user explicitly asks to tare or zero the scale and the bowl is empty. " +
        "Taring with food in the bowl corrupts all following weight readings. " +
        "Never use this tool to reset meal counts or feeding history. " +
        "The tool checks that the device is online, asks the Commands Function to send the tare command, and waits for the result recorded through ingestion. " +
        "If the device is offline or unknown, the command is not sent. " +
        "Optional device_id defaults to the configured feeder (feeder-01 unless overridden) and must match feeder-NN.";

    private static readonly JsonSerializerOptions StructuredJson = new()
    {
        PropertyNamingPolicy = null
    };

    private readonly TareScale _tareScale;
    private readonly McpOptions _options;

    public TareScaleTools(TareScale tareScale, McpOptions options)
    {
        ArgumentNullException.ThrowIfNull(tareScale);
        ArgumentNullException.ThrowIfNull(options);
        _tareScale = tareScale;
        _options = options;
    }

    [McpServerTool(
        Name = "tare_scale",
        ReadOnly = false,
        Destructive = true,
        Idempotent = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(TareScaleResultDto))]
    [Description(ToolDescription)]
    public async Task<CallToolResult> TareScaleAsync(
        [Description("Device identifier in feeder-NN form, for example feeder-01. Omit to use the configured default device.")]
        string? device_id = null,
        CancellationToken cancellationToken = default)
    {
        var deviceId = string.IsNullOrWhiteSpace(device_id) ? _options.DefaultDeviceId : device_id;
        if (!DeviceIdFormat.IsValid(deviceId))
        {
            throw new McpException(
                $"device_id must match feeder-NN (for example feeder-01). Received '{deviceId}'.");
        }

        TareScaleResult result;
        try
        {
            result = await _tareScale
                .ExecuteAsync(deviceId, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (CommandsTareException ex)
        {
            throw new McpException(ex.Message);
        }

        var dto = Map(result);
        var structured = JsonSerializer.SerializeToElement(dto, StructuredJson);
        return new CallToolResult
        {
            Content = [new TextContentBlock { Text = FormatText(dto, _tareScale.Options.WaitSeconds) }],
            StructuredContent = structured
        };
    }

    internal static TareScaleResultDto Map(TareScaleResult result) =>
        new(
            result.DeviceId,
            result.RequestId,
            FormatOutcome(result.Outcome),
            result.ErrorCode,
            result.ElapsedSeconds,
            result.Reason);

    internal static string FormatText(TareScaleResultDto result, int waitSeconds)
    {
        var elapsed = result.ElapsedSeconds.ToString("0.###", CultureInfo.InvariantCulture);
        return result.Outcome switch
        {
            "succeeded" =>
                $"{result.DeviceId} tare succeeded in {elapsed} s. request_id {result.RequestId}.",
            "failed" =>
                $"{result.DeviceId} tare failed with {result.ErrorCode}. request_id {result.RequestId}.",
            "no_response" =>
                $"{result.DeviceId} tare had no response after {waitSeconds} s. request_id {result.RequestId}. The result may still arrive later and be recorded.",
            "not_sent" =>
                $"{result.DeviceId} tare was not sent: {result.Reason}",
            _ => $"{result.DeviceId} tare outcome is {result.Outcome}."
        };
    }

    private static string FormatOutcome(TareScaleOutcome outcome) =>
        outcome switch
        {
            TareScaleOutcome.Succeeded => "succeeded",
            TareScaleOutcome.Failed => "failed",
            TareScaleOutcome.NoResponse => "no_response",
            TareScaleOutcome.NotSent => "not_sent",
            _ => outcome.ToString().ToLowerInvariant()
        };
}
