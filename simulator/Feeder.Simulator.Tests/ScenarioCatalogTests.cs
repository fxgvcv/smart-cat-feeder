using Feeder.Simulator.Scenarios;

namespace Feeder.Simulator.Tests;

public sealed class ScenarioCatalogTests
{
    [Theory]
    [InlineData("idle")]
    [InlineData("meal")]
    [InlineData("nibbles")]
    [InlineData("refill")]
    [InlineData("day")]
    public void Known_scenarios_resolve(string name)
    {
        var scenario = ScenarioCatalog.Get(name);
        Assert.Equal(name, scenario.Name);
        Assert.True(scenario.DurationSeconds > 0);
        Assert.False(string.IsNullOrWhiteSpace(scenario.ExpectedCloudOutcome));
    }

    [Fact]
    public void Meal_true_weights_drop_twelve_grams_across_three_plateaus()
    {
        var meal = ScenarioCatalog.Meal();
        Assert.Equal(200.0m, meal.TrueWeightAt(0));
        Assert.Equal(196.0m, meal.TrueWeightAt(40));
        Assert.Equal(192.0m, meal.TrueWeightAt(100));
        Assert.Equal(188.0m, meal.TrueWeightAt(200));
        Assert.Equal(12.0m, 200.0m - 188.0m);
    }
}
