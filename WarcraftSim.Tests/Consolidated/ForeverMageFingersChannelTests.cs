using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageFingersChannelTests
{
    private static MageSimRequest Channel(string spell)
    {
        var request = MageSimRequest.CreatePreset("frost");
        request.PrePullSpell = "frostbolt";
        request.CustomPriority = [spell];
        request.DurationSeconds = 4.8m;
        request.Character.BaseStats.Values["intellect"] = 500m;
        request.SpellCritPercent = 0m;
        request.BaseSpellHitPercent = 100m;
        request.Tuning.FingersOfFrostChancePercentPerRank = 50m;
        request.UseEvocation = false;
        return request;
    }

    [Fact]
    public void BlizzardKeepsBothChargesAndItsTicksIgnoreShatter()
    {
        var request = Channel("blizzard");
        var runner = new MageSimRunner();
        foreach (var seed in Enumerable.Range(1,32))
        {
            request.Seed = seed;
            var result = runner.Run(request);
            if (result.FingersOfFrostProcs == 0) continue;
            Assert.Equal(2m, result.Run.CustomMetrics["mage-fingers-charges-end"]);
            var ticks = result.Run.Timeline.Where(e => e.Type == CombatEventType.Damage &&
                e.AbilityKey == "blizzard").Select(e => e.IsCritical).ToArray();
            Assert.NotEmpty(ticks);
            request.Talents.Ranks["shatter"] = 0;
            var control = runner.Run(request);
            Assert.Equal(ticks, control.Run.Timeline.Where(e => e.Type == CombatEventType.Damage &&
                e.AbilityKey == "blizzard").Select(e => e.IsCritical).ToArray());
            return;
        }
        Assert.Fail("Seed range produced no opening Fingers proc.");
    }

    [Fact]
    public void EachLandedMissileSpendsOneChargeAndMissesSpendNone()
    {
        var request = Channel("arcane-missiles");
        request.BaseSpellHitPercent = 50m;
        var runner = new MageSimRunner();
        var sawTwoLands = false;
        var sawMiss = false;
        foreach (var seed in Enumerable.Range(1,128))
        {
            request.Seed = seed;
            var result = runner.Run(request);
            if (result.FingersOfFrostProcs == 0) continue;
            var ticks = result.Run.Timeline.Where(e => e.Type == CombatEventType.Damage &&
                e.AbilityKey == "arcane-missiles" && e.IsChannelTick).ToArray();
            Assert.NotEmpty(ticks);
            var landed = ticks.Count(e => e.ResultKey is "hit" or "critical");
            Assert.Equal(Math.Max(0m, 2m - landed), result.Run.CustomMetrics["mage-fingers-charges-end"]);
            sawTwoLands |= landed >= 2;
            sawMiss |= landed < 2 && ticks.Length > landed;
            if (sawTwoLands && sawMiss) return;
        }
        Assert.Fail("Expected both charge depletion and misses with charges remaining.");
    }
}
