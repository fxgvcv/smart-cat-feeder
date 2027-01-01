using Feeder.Domain.Services;
using Feeder.Infrastructure.Hosting;

namespace Feeder.Infrastructure.Tests;

public sealed class PresenceThresholdsBindingTests
{
    [Fact]
    public void Defaults_match_domain_record_defaults()
    {
        Assert.True(PresenceThresholdsBinding.IsDefault(new PresenceThresholds()));
        Assert.Null(PresenceThresholdsBinding.NonDefaultWarning(new PresenceThresholds()));
        Assert.Equal(600, PresenceThresholdsBinding.Defaults.OfflineAfterSeconds);
    }

    [Fact]
    public void Non_default_offline_after_produces_warning()
    {
        var thresholds = new PresenceThresholds { OfflineAfterSeconds = 30 };
        Assert.False(PresenceThresholdsBinding.IsDefault(thresholds));
        var warning = PresenceThresholdsBinding.NonDefaultWarning(thresholds);
        Assert.NotNull(warning);
        Assert.Contains("OfflineAfterSeconds=30", warning, StringComparison.Ordinal);
        Assert.Contains("600", warning, StringComparison.Ordinal);
    }
}
