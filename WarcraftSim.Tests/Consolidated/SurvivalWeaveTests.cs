using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class SurvivalWeaveTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(.5)]
    public void ReadyMainHandCanSpendRaptorDuringAShortMeleeVisit(double travel)
    {
        var r = HunterRaidBuilds.Survival();
        r.DurationSeconds = 25;
        r.CombatMode = "weave";
        r.WeaveStartRanged = true;
        r.WeaveTravelSeconds = (decimal)travel;
        r.WeaveMinimumMeleeSeconds = 1;
        r.WeaveRangedSeconds = 7;
        r.UseRapidFire = r.UseAspectOfTheHawk = r.UseLacerate = false;
        r.Tuning.MeleeWeaponSpeedSeconds = 4;
        r.Tuning.TargetDodgePercent = r.Tuning.TargetParryPercent = 0;
        r.Tuning.HitChancePercent = 100;
        r.CustomPriority = ["raptor-strike", "aimed-shot"];
        var events = new SurvivalHunterSimRunner().Run(r).Run.Timeline;
        var strikes = events.Where(e => e.AbilityKey == "raptor-strike" &&
            e.Type == CombatEventType.Damage).ToList();
        Assert.True(strikes.Count >= 2);
        Assert.InRange(strikes[0].TimeSeconds, 7m + (decimal)travel, 8m + (decimal)travel);
        Assert.Equal(strikes.Count, events.Count(e => e.AbilityKey == "raptor-strike" &&
            e.Type == CombatEventType.ResourceChanged && e.Amount < 0m));
    }

    [Fact]
    public void PrepullFrenzyExpiresWithoutChangingTheWeaponRoll()
    {
        var r = HunterRaidBuilds.Survival();
        r.DurationSeconds = 15;
        r.Talents.Ranks = new();
        r.UseRapidFire = r.UseAspectOfTheHawk = false;
        r.Tuning.HitChancePercent = 100;
        r.Tuning.CriticalChancePercent = r.Tuning.TargetArmor = 0;
        r.Tuning.RangedWeaponMinDamage = r.Tuning.RangedWeaponMaxDamage = 100;
        r.MajorFrenzyRemainingSeconds = 6;
        var shots = new SurvivalHunterSimRunner().Run(r).Run.Timeline
            .Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "auto-shot").ToList();
        Assert.Equal(80m * r.Tuning.RangedWeaponSpeedSeconds / 14m,
            shots.First().Amount!.Value - shots.Last().Amount!.Value, 3);
    }
}
