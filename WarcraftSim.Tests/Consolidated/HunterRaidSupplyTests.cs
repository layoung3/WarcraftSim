using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class HunterRaidSupplyTests
{
    [Fact]
    public void QuiverShortensTheIntervalWithoutReducingAmmunitionDamage()
    {
        var request = HunterRaidBuilds.Marksmanship();
        request.Tuning.HitChancePercent = 100;
        request.Tuning.CriticalChancePercent = 0;
        request.Tuning.WeaponMinDamage = request.Tuning.WeaponMaxDamage = 100;
        request.Tuning.WeaponSpeedSeconds = 3;
        request.Tuning.TargetArmor = 0;
        request.UseRapidFire = request.UseAspectOfTheHawk = false;
        request.CaptureTimeline = true;
        request.DurationSeconds = 10;
        CombatEvent[] Shots() => new MarksmanshipHunterSimRunner().Run(request).Run.Timeline
            .Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "auto-shot").ToArray();

        var bare = Shots();
        request.AmmunitionItemId = 18042;
        var arrows = Shots();
        request.QuiverItemId = 18714;
        var quiver = Shots();
        Assert.True(arrows[0].Amount > bare[0].Amount);
        Assert.Equal(arrows[0].Amount, quiver[0].Amount);
        Assert.Equal(3m, arrows[1].TimeSeconds - arrows[0].TimeSeconds);
        Assert.Equal(3m / 1.15m, quiver[1].TimeSeconds - quiver[0].TimeSeconds, 3);
        request.AmmunitionItemId = -1;
        Assert.Throws<ArgumentException>(() => Shots());
    }

    [Fact]
    public void WisdomAddsThirtySixManaPerFiveToEachRaidBuild()
    {
        var bm = HunterRaidBuilds.BeastMastery();
        var mm = HunterRaidBuilds.Marksmanship();
        var sv = HunterRaidBuilds.Survival();
        foreach (var modifiers in new[] { bm.ExternalModifiers, mm.ExternalModifiers, sv.ExternalModifiers })
            modifiers.Buffs = ["greater-blessing-of-wisdom"];
        Assert.Equal(bm.Tuning.HunterMp5 + 36, ForeverExternalHunterStatAdapter.Apply(bm).Tuning.HunterMp5);
        Assert.Equal(mm.Tuning.ManaPerFiveSeconds + 36, ForeverExternalHunterStatAdapter.Apply(mm).Tuning.ManaPerFiveSeconds);
        Assert.Equal(sv.Tuning.ManaPerFiveSeconds + 36, ForeverExternalHunterStatAdapter.Apply(sv).Tuning.ManaPerFiveSeconds);
    }

    [Fact]
    public void RankEightStingUsesTheLoggedBaseCost()
    {
        var bm = HunterRaidBuilds.BeastMastery();
        bm.Tuning.SerpentStingMana = 230;
        bm.Tuning.SerpentStingTickDamage = 100;
        var sv = HunterRaidBuilds.Survival();
        sv.Tuning.SerpentStingMana = 230;
        sv.Tuning.SerpentStingTickDamage = 100;
        var results = new[] { new BeastMasteryHunterSimRunner().Run(bm).Run, new SurvivalHunterSimRunner().Run(sv).Run };
        foreach (var run in results)
            Assert.Contains(run.Timeline, e => e.AbilityKey == "serpent-sting" && e.ResourceKey == "mana" && e.Amount == -230);
    }

    [Fact]
    public void PredatorsEdgeCompoundsOnRaptorStrike()
    {
        var request = HunterRaidBuilds.Survival();
        request.CombatMode = "melee";
        request.Talents.Ranks = new()
        {
            ["improved-tracking"] = 5, ["savage-strikes"] = 2, ["survivalist"] = 5,
            ["surefooted"] = 3, ["predators-edge"] = 5
        };
        request.UseRapidFire = request.UseAspectOfTheHawk = request.UseLacerate = false;
        request.Tuning.HitChancePercent = request.Tuning.CriticalChancePercent = 100;
        request.Tuning.TargetArmor = request.Tuning.TargetDodgePercent = request.Tuning.TargetParryPercent = 0;
        request.Tuning.MeleeWeaponMinDamage = request.Tuning.MeleeWeaponMaxDamage = 100;
        var result = new SurvivalHunterSimRunner().Run(request);
        var strike = result.Run.Timeline.First(e => e.Type == CombatEventType.Damage && e.AbilityKey == "raptor-strike");
        var normal = 100 + request.Tuning.RaptorStrikeBonusDamage +
            request.Tuning.MeleeAttackPower * request.Tuning.MeleeWeaponSpeedSeconds / 14;
        Assert.Equal(normal * 2.69m, strike.Amount!.Value, 3);
    }
}
