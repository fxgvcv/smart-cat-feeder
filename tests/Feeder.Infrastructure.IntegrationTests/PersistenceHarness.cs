using Feeder.Application.Abstractions;
using Feeder.Infrastructure.Persistence;

namespace Feeder.Infrastructure.IntegrationTests;

internal sealed class PersistenceHarness : IAsyncDisposable
{
    public PersistenceHarness(FeederDbContext db)
    {
        Db = db;
        Readings = new ReadingRepository(db);
        FeedingEvents = new FeedingEventRepository(db);
        DetectorStates = new DetectorStateRepository(db);
        DeviceStatuses = new DeviceStatusRepository(db);
        UnitOfWork = new UnitOfWork(db, Readings);
    }

    public FeederDbContext Db { get; }

    public ReadingRepository Readings { get; }

    public FeedingEventRepository FeedingEvents { get; }

    public DetectorStateRepository DetectorStates { get; }

    public DeviceStatusRepository DeviceStatuses { get; }

    public UnitOfWork UnitOfWork { get; }

    public ValueTask DisposeAsync() => Db.DisposeAsync();
}
