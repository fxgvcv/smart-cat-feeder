using System.Text.Json;
using Feeder.Domain.Services;

namespace Feeder.Infrastructure.Persistence;

/// <summary>
/// Serializes <see cref="DetectorSnapshot"/> to JSON for <c>DetectorStates.StateJson</c>.
/// </summary>
internal static class DetectorSnapshotSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = null
    };

    public static string Serialize(DetectorSnapshot snapshot) =>
        JsonSerializer.Serialize(snapshot, Options);

    public static DetectorSnapshot Deserialize(string json)
    {
        var snapshot = JsonSerializer.Deserialize<DetectorSnapshot>(json, Options);
        if (snapshot is null)
        {
            throw new InvalidOperationException("Detector state JSON deserialized to null.");
        }

        if (snapshot.Window is null)
        {
            throw new InvalidOperationException("Detector state JSON is missing the window.");
        }

        return snapshot;
    }
}
