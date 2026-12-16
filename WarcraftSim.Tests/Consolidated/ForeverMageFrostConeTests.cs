using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using Xunit;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageFrostConeTests
{
    private static MageSimRequest Frost()
    {
        var request = MageSimRequest.CreatePreset("frost");
        request.UseConeOfCold = true;
        request.ProjectileMode = "distance";
        request.ProjectileDistanceYards = 10m;
        request.DurationSeconds = 38m;
        request.Character.BaseStats.Values["mana"] = 20000m;
        request.BaseSpellHitPercent = 100m;
        request.SpellCritPercent = 0m;
        request.UseFingersOfFrost = false;
        return request;
    }

    [Theory]
    [InlineData("distance", 10, false, "adaptive")]
    [InlineData("distance", 11, true, "adaptive")]
    [InlineData("distance", 10, true, "legacy")]
    [InlineData("logs", 10, true, "adaptive")]
    [InlineData("instant", 0, true, "adaptive")]
    public void AutomaticConeNeedsExplicitCloseDistanceAndAdaptiveOptIn(
        string mode, int distance, bool enabled, string policy)
    {
        var request = Frost();
        request.ProjectileMode = mode;
        request.ProjectileDistanceYards = distance;
        request.UseConeOfCold = enabled;
        request.RotationPolicy = policy;
        Assert.DoesNotContain(MageAdaptiveRotation.Build(request).Entries, e => e.AbilityKey == "cone-of-cold");
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(1, 112)]
    [InlineData(2, 123)]
    [InlineData(3, 135)]
    public void FiveLandedBoltsEnableConeWithRankedDamageAndColdSnap(int rank, int percent)
    {
        var request = Frost();
        request.Character.BaseStats.Values["spell-power"] = 0m;
        request.Talents.Ranks["improved-cone-of-cold"] = rank;
        var events = new MageSimRunner().Run(request).Run.Timeline;
        var cones = events.Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "cone-of-cold").ToArray();
        Assert.True(cones.Length >= 2);
        Assert.Equal(5, events.Count(e => e.AbilityKey == "frostbolt" && e.Type == CombatEventType.Damage &&
            e.TimeSeconds < cones[0].TimeSeconds));
        Assert.Equal(340m * 2m * percent / 100m, cones[0].Amount);
        var reset = Assert.Single(events, e => e.Type == CombatEventType.AbilityCastStarted && e.AbilityKey == "cold-snap");
        Assert.InRange(reset.TimeSeconds, cones[0].TimeSeconds, cones[0].TimeSeconds + 3m);
    }

    [Fact]
    public void NoWinterStacksMeansNoAutomaticSingleTargetConeOrReset()
    {
        var request = Frost();
        request.UseWintersChill = false;
        var events = new MageSimRunner().Run(request).Run.Timeline;
        Assert.DoesNotContain(events, e => e.AbilityKey is "cone-of-cold" or "cold-snap");
    }

    [Fact]
    public void ThreeEnemiesPermitFingersToTriggerConeWithoutWinterStacks()
    {
        var request = Frost();
        request.AdditionalTargets = 2;
        request.UseWintersChill = false;
        request.UseFingersOfFrost = true;
        request.Tuning.FingersOfFrostChancePercentPerRank = 50m;
        var events = new MageSimRunner().Run(request).Run.Timeline;
        var targets = events.Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "cone-of-cold")
            .Select(e => e.TargetActorKey).Distinct().ToArray();
        Assert.Equal(3, targets.Length);
    }
}
