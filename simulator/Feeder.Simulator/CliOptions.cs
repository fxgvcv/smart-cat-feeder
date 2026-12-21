namespace Feeder.Simulator;

/// <summary>
/// Command-line options for a simulator run.
/// </summary>
public sealed record CliOptions(
    string Scenario,
    string DeviceId,
    string Host,
    int Port,
    int Speed,
    int HeartbeatSeconds,
    int ClockOffsetSeconds,
    bool Noise)
{
    public static CliOptions Parse(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        string? scenario = null;
        var deviceId = "feeder-01";
        var host = "127.0.0.1";
        var port = 1883;
        var speed = 1;
        var heartbeatSeconds = 300;
        var clockOffsetSeconds = 0;
        var noise = false;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--scenario":
                    scenario = RequireValue(args, ref i, arg);
                    break;
                case "--device":
                    deviceId = RequireValue(args, ref i, arg);
                    break;
                case "--host":
                    host = RequireValue(args, ref i, arg);
                    break;
                case "--port":
                    port = ParseInt(RequireValue(args, ref i, arg), arg);
                    break;
                case "--speed":
                    speed = ParseInt(RequireValue(args, ref i, arg), arg);
                    break;
                case "--heartbeat-seconds":
                    heartbeatSeconds = ParseInt(RequireValue(args, ref i, arg), arg);
                    break;
                case "--clock-offset-seconds":
                    clockOffsetSeconds = ParseInt(RequireValue(args, ref i, arg), arg);
                    break;
                case "--noise":
                    noise = true;
                    break;
                case "--help":
                case "-h":
                    throw new CliUsageException(HelpText);
                default:
                    throw new CliUsageException($"Unknown argument: {arg}{Environment.NewLine}{HelpText}");
            }
        }

        if (string.IsNullOrWhiteSpace(scenario))
        {
            throw new CliUsageException($"--scenario is required.{Environment.NewLine}{HelpText}");
        }

        if (speed < 1)
        {
            throw new CliUsageException("--speed must be at least 1.");
        }

        if (heartbeatSeconds < 1)
        {
            throw new CliUsageException("--heartbeat-seconds must be at least 1.");
        }

        if (port is < 1 or > 65535)
        {
            throw new CliUsageException("--port must be between 1 and 65535.");
        }

        return new CliOptions(
            scenario.Trim().ToLowerInvariant(),
            deviceId.Trim(),
            host.Trim(),
            port,
            speed,
            heartbeatSeconds,
            clockOffsetSeconds,
            noise);
    }

    public const string HelpText =
        """
        Usage: Feeder.Simulator --scenario <name> [--device feeder-01] [--host 127.0.0.1] [--port 1883]
                                [--speed N] [--heartbeat-seconds S] [--clock-offset-seconds S] [--noise]

        Scenarios: idle, meal, nibbles, refill, day

        Time always comes from the real clock (plus optional --clock-offset-seconds).
        Faster demos use --speed with Detection__WindowSeconds scaled in the Function; timestamps stay real.
        """;

    private static string RequireValue(string[] args, ref int index, string name)
    {
        if (index + 1 >= args.Length)
        {
            throw new CliUsageException($"Missing value for {name}.");
        }

        index++;
        return args[index];
    }

    private static int ParseInt(string value, string name)
    {
        if (!int.TryParse(value, out var parsed))
        {
            throw new CliUsageException($"{name} must be an integer.");
        }

        return parsed;
    }
}

public sealed class CliUsageException : Exception
{
    public CliUsageException(string message)
        : base(message)
    {
    }
}
