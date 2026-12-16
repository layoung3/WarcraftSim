using WarcraftSim.Api.Simulation;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverShadowMeditationTests
{
    private static ShadowPriestSimRequest Setup(int rank)
    {
        var request = new ShadowPriestSimRequest { DurationSeconds = 12m };
        request.Talents.DisciplinePointsSpent = 15;
        request.Talents.ShadowPointsSpent = 36;
        request.Talents.Ranks["meditation"] = rank;
        request.Character.BaseStats.Values["spirit"] = 240m;
        return request;
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 17)]
    [InlineData(2, 33)]
    [InlineData(3, 50)]
    public void MeditationRestoresManaDuringCasts(int rank, int percent)
    {
        var runner = new ShadowPriestSimRunner();
        var result = runner.Run(Setup(rank));
        Assert.Equal(36.25m, result.Run.CustomMetrics["priest-spirit-regen-per-second"]);
        Assert.Equal(percent / 100m, result.Run.CustomMetrics["priest-casting-regen-fraction"]);
        if (rank > 0) Assert.True(result.EndingMana > runner.Run(Setup(rank-1)).EndingMana);
    }

    [Fact]
    public void RegenerationCapsAndLinearOverridesAreExplicit()
    {
        var setup = Setup(3);
        setup.ManaRegenerationWhileCastingFraction = .8m;
        setup.Character.BaseStats.Values["spirit"] = 40;
        var runner = new ShadowPriestSimRunner();
        var result = runner.Run(setup);
        Assert.Equal(10m, result.Run.CustomMetrics["priest-spirit-regen-per-second"]);
        Assert.Equal(1m, result.Run.CustomMetrics["priest-casting-regen-fraction"]);
        setup.StatAssumptions.SpiritManaRegenerationPerSecondPerPoint = 0;
        Assert.Equal(0m, runner.Run(setup).Run.CustomMetrics["priest-spirit-regen-per-second"]);
        setup.Talents.DisciplinePointsSpent = 12;
        Assert.Throws<ArgumentException>(() => runner.Run(setup));
    }
}
