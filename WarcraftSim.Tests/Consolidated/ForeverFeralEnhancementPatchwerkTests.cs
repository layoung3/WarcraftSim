using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Druid;
using WarcraftSim.Data.Forever.Shaman;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverFeralEnhancementPatchwerkTests
{
    private static FeralDruidSimRequest Cat()
    {
        var request = new FeralDruidSimRequest
        {
            Tuning = ForeverFeralDruidTuning.CurrentCat(), CaptureTimeline = true,
            Seed = 41001, DurationSeconds = 30m
        };
        request.Tuning.WeaponDps = 56.5m;
        request.Tuning.AttackPower = 1125m;
        request.Tuning.MeleeCritPercent = request.Tuning.OmenProcPercent = 0m;
        request.Tuning.MeleeHitPercent = 100m;
        return request;
    }

    [Fact]
    public void CatAppliesPoisedOnceAndUsesTheTrainerRanks()
    {
        var request = Cat();
        Assert.Equal(100m, FeralDruidSimRunner.Preview(request).StartingEnergy);
        var timeline = new FeralDruidSimRunner().Run(request).Run.Timeline;
        var energy = timeline.Where(e => e.ResourceKey == "energy" && e.Amount < 0).ToArray();
        Assert.Equal("rake", energy[0].AbilityKey);
        Assert.Equal(-30m, energy[0].Amount);
        Assert.Contains(energy, e => e.AbilityKey == "rake" && e.Amount == -40m);
        var hits = timeline.Where(e => e.Type == CombatEventType.Damage).ToList();
        Assert.Contains(hits, e => e.AbilityKey == "rake" && !e.IsPeriodic && e.Amount == 149.125m);
        Assert.Contains(hits, e => e.AbilityKey == "rake" && e.IsPeriodic && e.Amount == 115.125m);
        Assert.Contains(hits, e => e.AbilityKey == "rip" && e.IsPeriodic && e.Amount == 197.9m);
        Assert.Contains(hits, e => e.AbilityKey == "shred" && e.Amount == (56.5m + 1125m / 14m + 80m) * 2m);
    }

    [Fact]
    public void AvoidedCatOpenerRefundsOnlyItsDiscountedCost()
    {
        var request = Cat();
        request.Tuning.MeleeHitPercent = 0;
        request.DurationSeconds = .5m;
        var timeline = new FeralDruidSimRunner().Run(request).Run.Timeline;
        Assert.Contains(timeline, e => e.AbilityKey == "rake-miss-refund" && e.Amount == 24m);
    }

    [Fact]
    public void StormstrikeBoostsOneLandedShockAndLeavesTheSecondAtItsNormalPriceAndDamage()
    {
        var request = new EnhancementShamanSimRequest
        {
            Tuning = ForeverEnhancementShamanTuning.Current(), DurationSeconds = 7.9m,
            BaseMeleeHitPercent = 100m, BaseSpellHitPercent = 100m, CriticalChancePercent = 0m,
            UseWindfuryWeapon = false, UseWindfuryTotem = false,
            UseRageOfTheFarseer = false, CaptureTimeline = true, Seed = 41001
        };
        request.Talents.Ranks = new() { ["stormstrike"] = 1 };
        request.Character.BaseStats.Set("spell-power", 700m);
        var timeline = new EnhancementShamanSimRunner().Run(request).Run.Timeline;
        var shocks = timeline.Where(e => e.AbilityKey == "earth-shock").ToArray();
        Assert.Equal(new decimal?[] { 961.44m, 801.2m },
            shocks.Where(e => e.Type == CombatEventType.Damage).Select(e => e.Amount));
        Assert.Equal(new decimal?[] { -450m, -450m },
            shocks.Where(e => e.ResourceKey == "mana" && e.Amount < 0m).Select(e => e.Amount));
    }
}
