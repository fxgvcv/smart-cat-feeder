using System.Reflection;
using Azure.Messaging.EventHubs;
using Feeder.Application.Abstractions;
using Feeder.Application.Ingestion;
using Feeder.Domain.Entities;
using Feeder.Domain.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Feeder.Functions.Ingestion.Tests;

public sealed class IngestTelemetryTests
{
    [Fact]
    public async Task Run_forwards_the_batch_to_the_processor()
    {
        var harness = new Harness();
        var function = new IngestTelemetry(harness.Processor);

        await function.Run(
            [Event(CloudEventFixtures.TelemetryWithData())],
            TestContext.Current.CancellationToken);

        Assert.Single(harness.StoredReadings);
        await harness.UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Constructor_rejects_a_null_processor()
    {
        Assert.Throws<ArgumentNullException>(() => new IngestTelemetry(null!));
    }

    [Fact]
    public void Run_has_infinite_exponential_backoff_retry()
    {
        var method = typeof(IngestTelemetry).GetMethod(nameof(IngestTelemetry.Run));
        Assert.NotNull(method);

        var retry = method.GetCustomAttribute<ExponentialBackoffRetryAttribute>();
        Assert.NotNull(retry);
        Assert.Equal(-1, retry.MaxRetryCount);
        Assert.Equal("00:00:04", retry.MinimumInterval);
        Assert.Equal("00:15:00", retry.MaximumInterval);
    }

    [Fact]
    public void AddIngestionServices_registers_the_use_case_when_the_connection_string_is_present()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:FeederSql"] =
                    "Server=tcp:localhost,1433;Initial Catalog=feeder;Authentication=Active Directory Managed Identity;"
            })
            .Build();
        var services = new ServiceCollection();

        services.AddIngestionServices(configuration);

        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(ProcessTelemetryBatch));
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(RecordDeviceStatus));
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(TelemetryBatchProcessor));
    }

    [Fact]
    public void AddIngestionServices_throws_when_the_connection_string_is_missing()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();

        var exception = Assert.Throws<InvalidOperationException>(
            () => services.AddIngestionServices(configuration));

        Assert.Contains("ConnectionStrings:FeederSql", exception.Message, StringComparison.Ordinal);
    }

    private static EventData Event(string body) =>
        EventHubsModelFactory.EventData(
            eventBody: BinaryData.FromString(body),
            partitionKey: "feeder/feeder-01/telemetry",
            sequenceNumber: 1,
            offsetString: "1",
            enqueuedTime: CloudEventFixtures.EnqueuedAt);

    private sealed class Harness
    {
        public Harness()
        {
            DetectorStates.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns((DetectorState?)null);
            DeviceStatuses.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns((DeviceStatus?)null);
            TareRequests.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns((TareRequest?)null);
            Readings
                .When(repository => repository.Add(
                    Arg.Any<WeightReading>(),
                    Arg.Any<DateTimeOffset>(),
                    Arg.Any<bool>()))
                .Do(call => StoredReadings.Add(call.ArgAt<WeightReading>(0)));

            Processor = new TelemetryBatchProcessor(
                new ProcessTelemetryBatch(DetectorStates, Readings, FeedingEvents, UnitOfWork),
                new RecordDeviceStatus(DeviceStatuses, UnitOfWork),
                new HandleTareResult(TareRequests, UnitOfWork),
                new EnabledLogger<TelemetryBatchProcessor>());
        }

        public IDetectorStateRepository DetectorStates { get; } = Substitute.For<IDetectorStateRepository>();

        public IReadingRepository Readings { get; } = Substitute.For<IReadingRepository>();

        public IFeedingEventRepository FeedingEvents { get; } = Substitute.For<IFeedingEventRepository>();

        public IDeviceStatusRepository DeviceStatuses { get; } = Substitute.For<IDeviceStatusRepository>();

        public ITareRequestRepository TareRequests { get; } = Substitute.For<ITareRequestRepository>();

        public IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();

        public TelemetryBatchProcessor Processor { get; }

        public List<WeightReading> StoredReadings { get; } = [];
    }
}
