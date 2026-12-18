using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class SurvivalRaidEventsTests
{
    private static SurvivalHunterSimRequest Profile()
    {
        var r = HunterRaidBuilds.Survival();
        r.DurationSeconds = 25;
        r.Talents.Ranks = new();
        r.UseRapidFire = r.UseAspectOfTheHawk = r.UseLacerate = false;
        r.CombatMode = "weave";
        r.WeaveStartRanged = true;
        r.WeaveTravelSeconds = .5m;
        r.Tuning.HitChancePercent = 100;
        r.Tuning.TargetDodgePercent = r.Tuning.TargetParryPercent = 0;
        r.Tuning.CriticalChancePercent = r.Tuning.TargetArmor = 0;
        r.CustomPriority = ["raptor-strike", "aimed-shot"];
        r.RaidEvents = new() { MeleeWindows = [new(6, 8), new(16, 17)] };
        return r;
    }

    [Fact]
    public void ManaReturnsRespectTimeAndCapAndMeleeVisitsConstrainSwings()
    {
        var r = Profile();
        r.RaidEvents!.WisdomReturns = [new(.1m, 59), new(5m, 59)];
        var events = new SurvivalHunterSimRunner().Run(r).Run.Timeline;
        var mana = events.Where(e => e.AbilityKey == "judgement-of-wisdom").ToList();
        Assert.Equal(2, mana.Count);
        Assert.Equal(0m, mana[0].Amount);
        Assert.Equal(59m, mana[1].Amount);
        Assert.Equal(5m, mana[1].TimeSeconds);
        var strikes = events.Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "raptor-strike").ToList();
        Assert.Equal(2, strikes.Count);
        Assert.InRange(strikes[0].TimeSeconds, 6m, 8m);
        Assert.InRange(strikes[1].TimeSeconds, 16m, 17m);
    }

    [Fact]
    public void WindowsMustLeaveRoomForBothTravelLegs()
    {
        var r = Profile();
        r.RaidEvents!.MeleeWindows = [new(5, 7), new(7.9m, 10)];
        Assert.Throws<ArgumentException>(() => new SurvivalHunterSimRunner().Run(r));
    }

    [Fact]
    public void ItemProcsRequireEquipmentAndSlicerWoundRequiresMelee()
    {
        var r = Profile();
        r.DurationSeconds = 180m;
        r.TwoHandedMeleeWeapon = true;
        r.RaidEvents!.MeleeWindows = [];
        r.CombatMode = "ranged";
        r.RaidEvents.BlackrockSlicer = r.RaidEvents.HeartOfWyrmthalak = true;
        var runner = new SurvivalHunterSimRunner();
        var ranged = runner.Run(r);
        Assert.False(ranged.DamageByAbility.ContainsKey("wound"));
        Assert.True(ranged.DamageByAbility["flame-lash"] > 0m);
        r.CombatMode = "melee";
        r.Tuning.MeleeWeaponSpeedSeconds = 4;
        var melee = runner.Run(r);
        var ticks = melee.Run.Timeline.Where(e => e.Type == CombatEventType.Damage &&
            e.AbilityKey == "wound" && e.IsPeriodic).ToList();
        Assert.NotEmpty(ticks);
        Assert.All(ticks, tick => Assert.Equal(13m, tick.Amount));
        r.RaidEvents = null;
        Assert.DoesNotContain(runner.Run(r).Run.Timeline, e => e.AbilityKey is "flame-lash" or "wound");
    }
}
