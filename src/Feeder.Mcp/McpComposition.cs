using Feeder.Application.Abstractions;
using Feeder.Application.Commands;
using Feeder.Application.Queries;
using Feeder.Domain.ValueObjects;
using Feeder.Infrastructure;
using Feeder.Infrastructure.Commands;
using Feeder.Infrastructure.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Feeder.Mcp;

/// <summary>
/// Registers meal, presence, and tare queries, the Commands Function HTTP client, SQL adapters, clock, time zone, and MCP options.
/// </summary>
public static class McpComposition
{
    public static IServiceCollection AddMcpServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString("FeederSql");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:FeederSql is required. In Azure it uses Authentication=Active Directory Managed Identity and no password.");
        }

        var presenceThresholds = PresenceThresholdsConfiguration.Bind(configuration);
        services.AddSingleton(presenceThresholds);
        services.AddSingleton(new PresenceThresholdsWarningOptions
        {
            MessagePrefix = "MCP Presence thresholds: ",
            ThrowIfStopCancelled = true
        });
        services.AddSingleton(TimeProvider.System);
        services.AddHostedService<PresenceThresholdsWarningService>();

        var mcpOptions = configuration.GetSection(McpOptions.SectionName).Get<McpOptions>() ?? new McpOptions();
        if (string.IsNullOrWhiteSpace(mcpOptions.DefaultDeviceId))
        {
            mcpOptions = new McpOptions();
        }

        if (!DeviceIdFormat.IsValid(mcpOptions.DefaultDeviceId))
        {
            throw new InvalidOperationException(
                $"Mcp:DefaultDeviceId must match feeder-NN (for example feeder-01). Received '{mcpOptions.DefaultDeviceId}'.");
        }

        services.AddSingleton(mcpOptions);

        var timeZone = FeederTimeZone.Resolve(configuration[FeederTimeZone.ConfigurationKey]);
        services.AddSingleton(timeZone);

        var tareOptions = BindTareOptions(configuration);
        services.AddSingleton(tareOptions);

        var commandsOptions = BindCommandsOptions(configuration);
        services.AddSingleton(commandsOptions);
        services.AddHttpClient<ICommandsTareClient, HttpCommandsTareClient>(client =>
        {
            client.BaseAddress = NormalizeBaseUrl(commandsOptions.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        services.AddScoped<GetDevicePresence>();
        services.AddScoped<GetMeals>();
        services.AddScoped<GetTareRequest>();
        services.AddScoped<TareScale>();
        services.AddFeederInfrastructure(connectionString);
        return services;
    }

    internal static TareScaleOptions BindTareOptions(IConfiguration configuration)
    {
        var waitSeconds = TareScaleOptions.DefaultWaitSeconds;
        var waitText = configuration["Tare:WaitSeconds"];
        if (!string.IsNullOrWhiteSpace(waitText) && !int.TryParse(waitText, out waitSeconds))
        {
            throw new InvalidOperationException("Tare:WaitSeconds must be an integer.");
        }

        if (waitSeconds <= 0)
        {
            throw new InvalidOperationException("Tare:WaitSeconds must be greater than zero.");
        }

        return new TareScaleOptions { WaitSeconds = waitSeconds };
    }

    internal static CommandsTareClientOptions BindCommandsOptions(IConfiguration configuration)
    {
        var baseUrl = configuration["Commands:BaseUrl"];
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            baseUrl = CommandsTareClientOptions.DefaultBaseUrl;
        }

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException(
                $"Commands:BaseUrl must be an absolute http or https URL. Received '{baseUrl}'.");
        }

        var functionKey = configuration["Commands:FunctionKey"];
        return new CommandsTareClientOptions
        {
            BaseUrl = baseUrl,
            FunctionKey = string.IsNullOrWhiteSpace(functionKey) ? null : functionKey
        };
    }

    internal static Uri NormalizeBaseUrl(string baseUrl)
    {
        var trimmed = baseUrl.TrimEnd('/') + "/";
        return new Uri(trimmed, UriKind.Absolute);
    }
}
