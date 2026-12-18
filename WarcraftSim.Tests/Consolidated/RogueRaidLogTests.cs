using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class RogueRaidLogTests
{
    private static RogueSimRequest Profile()
    {
        var r = RogueRaidBuilds.Create("combat");
        r.CaptureTimeline = true;
        r.UseProvisionalLevel60Baseline = false;
        r.Character.BaseStats.Values = new()
        {
            ["attack-power"] = 1500m,
            ["spell-hit-chance-percent"] = 17m
        };
        r.TargetArmor = 0;
        r.Tuning.MainHandSpeedSeconds = 2.8m;
        r.Tuning.MainHandWeaponDamage = 128m;
        r.Tuning.MainHandHitPercent = r.Tuning.OffHandHitPercent = 100m;
        r.Seed = 41001;
        return r;
    }

    [Fact]
    public void RaidFinisherThresholdControlsPooling()
    {
        var r = Profile();
        r.CustomPriority = ["eviscerate", "sinister-strike"];
        int Builders(int threshold)
        {
            r.EviscerateMinimumComboPoints = threshold;
            return new RogueSimRunner().Run(r).Run.Timeline
                .Where(e => e.Type == CombatEventType.AbilityCastCompleted)
                .TakeWhile(e => e.AbilityKey != "eviscerate")
                .Count(e => e.AbilityKey == "sinister-strike");
        }
        Assert.Equal(3, Builders(3));
        Assert.Equal(5, Builders(5));
        Assert.Throws<ArgumentException>(() => Builders(6));
    }

    [Fact]
    public void DualWieldPenaltyOnlyReducesWhiteHitChance()
    {
        var r = Profile();
        r.UseDualWieldAttackTable = true;
        var events = new RogueSimRunner().Run(r).Run.Timeline;
        var misses = events.Where(e => e.ResultKey == "miss").ToArray();
        Assert.Contains(misses, e => e.AbilityKey == "rogue-main-hand");
        Assert.Contains(misses, e => e.AbilityKey == "rogue-off-hand");
        Assert.DoesNotContain(misses, e => e.AbilityKey == "sinister-strike");
    }

    [Fact]
    public void WindfuryUsesMainHandWithTotemPowerAndDoesNotRecurse()
    {
        var r = Profile();
        r.EnableWindfuryTotem = true;
        var strikes = new RogueSimRunner().Run(r).Run.Timeline
            .Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "windfury-totem-extra").ToArray();
        Assert.NotEmpty(strikes);
        Assert.All(strikes, e =>
        {
            Assert.Equal("main-hand", e.WeaponHandKey);
            Assert.Equal((128m + (1500m + 246m) * .2m) * (e.IsCritical ? 2 : 1), e.Amount);
        });
        for (var i = 1; i < strikes.Length; i++)
            Assert.True(strikes[i].TimeSeconds - strikes[i - 1].TimeSeconds >= .1m);
    }

    [Fact]
    public void RankFourDeadlyStacksScaleWithAttackPower()
    {
        var r = Profile();
        r.MainHandPoison = r.OffHandPoison = "deadly";
        var ticks = new RogueSimRunner().Run(r).Run.Timeline
            .Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "deadly-poison").ToArray();
        Assert.NotEmpty(ticks);
        const decimal atFiveStacks = 5m * (24m + 1500m * .0089m * 24m / 18m);
        Assert.Equal(atFiveStacks, ticks.Max(e => e.Amount)!.Value, 5);
        Assert.All(ticks, e => Assert.True(e.IsPeriodic));
    }
}
