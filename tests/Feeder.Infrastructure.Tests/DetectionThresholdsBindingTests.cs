using Feeder.Domain.Services;
using Feeder.Infrastructure.Hosting;

namespace Feeder.Infrastructure.Tests;

public sealed class DetectionThresholdsBindingTests
{
    [Fact]
    public void Defaults_match_domain_record_defaults()
    {
        Assert.True(DetectionThresholdsBinding.IsDefault(new DetectionThresholds()));
        Assert.Null(DetectionThresholdsBinding.NonDefaultWarning(new DetectionThresholds()));
    }

    [Fact]
    public void Non_default_window_produces_warning_that_clock_skew_is_not_scaled()
    {
        var thresholds = new DetectionThresholds { WindowSeconds = 5 };
        Assert.False(DetectionThresholdsBinding.IsDefault(thresholds));
        var warning = DetectionThresholdsBinding.NonDefaultWarning(thresholds);
        Assert.NotNull(warning);
        Assert.Contains("WindowSeconds=5", warning, StringComparison.Ordinal);
        Assert.Contains("Clock-skew", warning, StringComparison.Ordinal);
        Assert.Contains("not scaled", warning, StringComparison.OrdinalIgnoreCase);
    }
}
