using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class SurvivalHunterRaidTests
{
    private static SurvivalHunterSimRequest Profile()
    {
        var r = HunterRaidBuilds.Survival();
        r.Seed = 41001;
        var t = r.Tuning;
        t.Agility = 130;
        t.RangedAttackPower = 1000;
        t.HitChancePercent = 100;
        t.CriticalChancePercent = 7.657m;
        t.MaximumMana = 6026;
        t.ManaPerFiveSeconds = 600;
        t.SpiritRegenPerSecond = 15;
        t.RangedWeaponSpeedSeconds = 3;
        t.RangedWeaponMinDamage = 42;
        t.RangedWeaponMaxDamage = 79;
        return r;
    }

    [Fact]
    public void RangedLoneWolfUsesHastedShotsAndDropsTheMarkAtExpiry()
    {
        var r = Profile();
        var run = new SurvivalHunterSimRunner().Run(r);
        var events = run.Run.Timeline;
        Assert.Equal(0, run.PetDamage + run.MeleeDamage + run.TrapDamage);
        Assert.Equal(145m, run.Run.CustomMetrics["survival-effective-agility-at-pull"]);
        Assert.True(run.Run.CustomMetrics["survival-resourcefulness-seconds"] > 0);
        var casts = events.Where(e => e.Type == CombatEventType.AbilityCastStarted).ToList();
        Assert.Equal(new[] { "aspect-of-the-hawk", "rapid-fire", "serpent-sting", "arcane-shot", "aimed-shot" },
            casts.Take(5).Select(e => e.AbilityKey));
        Assert.Equal(new decimal[] { 0, 1.5m, 1.5m, 3, 4.5m }, casts.Take(5).Select(e => e.TimeSeconds));
        Assert.Equal(new decimal?[] { -110, -100, -250, -189, -310 },
            events.Where(e => e.ResourceKey == "mana" && e.Amount < 0).Take(5).Select(e => e.Amount));
        Assert.Equal(4.5m + 2m / 1.4m, events.First(e =>
            e.Type == CombatEventType.AbilityCastCompleted && e.AbilityKey == "aimed-shot").TimeSeconds, 6);
        var bolts = events.Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "arcane-shot").ToList();
        Assert.Equal(3.3m, bolts.First().TimeSeconds);
        Assert.True(bolts.Last().TimeSeconds > 170);
        foreach (var bolt in bolts)
        {
            var power = bolt.TimeSeconds < 98 ? 1385m : 1295m;
            Assert.Equal((196m + .105m * power) * 1.15m * (bolt.IsCritical ? 2.18m : 1m), bolt.Amount);
        }
        Assert.Equal(run.Dps, new SurvivalHunterSimRunner().Run(r).Dps);
    }

    [Fact]
    public void MultiShotLocksAimedShotUntilSixSecondsAfterCompletion()
    {
        var r = Profile();
        r.UseMultiShot = true;
        r.DurationSeconds = 15;
        var events = new SurvivalHunterSimRunner().Run(r).Run.Timeline;
        var shots = events.Where(e => e.AbilityKey == "multi-shot" && e.Type == CombatEventType.AbilityCastStarted).ToList();
        Assert.Equal(2, shots.Count);
        Assert.Equal(shots[0].TimeSeconds + .5m / 1.4m + 6m, shots[1].TimeSeconds, 6);
        Assert.DoesNotContain(events, e => e.AbilityKey == "aimed-shot" && e.Type == CombatEventType.AbilityCastStarted);
    }
}
