using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Druid;
using WarcraftSim.Data.Forever.Shaman;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverCasterSpellDamageTests
{
    [Fact]
    public void RestorationRanksRequireTheirOwnFirstTierAndScaleBothSchools()
    {
        var talents = BalanceTalentTree71427.CreatePreset();
        var baseline = ForeverBalanceDruidSpellbook.Create(talents, new(), 700);
        Assert.Equal((132m + 700m * .03m) * 1.10m * 1.10m,
            baseline.Single(a => a.Key == "hurricane").Effects.Single().MinimumValue);
        talents.Ranks["naturalist"] = 5;
        talents.RestorationPointsSpent = 5;
        Assert.Throws<ArgumentException>(talents.Validate);
        talents.Ranks["heart-of-the-wild"] = 5;
        talents.Ranks["reflection"] = 3;
        talents.RestorationPointsSpent = 13;
        talents.Validate();
        Assert.Equal(.50m, talents.CastingRegenFraction());
        var talented = ForeverBalanceDruidSpellbook.Create(talents, new(), 700);
        foreach (var key in new[] { "starfire", "moonfire", "wrath", "insect-swarm" })
        {
            var before = baseline.Single(a => a.Key == key).Effects;
            var after = talented.Single(a => a.Key == key).Effects;
            Assert.Equal(before.Select(e => e.MinimumValue * 1.10m), after.Select(e => e.MinimumValue));
        }
        var request = new BalanceDruidSimRequest { Talents = talents, DurationSeconds = 10 };
        request.Character.BaseStats.Set("intellect", 200);
        Assert.Equal(1376m + (220m - 20m) * 15m, new BalanceDruidSimRunner().Run(request).MaximumMana);
    }

    [Fact]
    public void ElementalSchoolBonusesApplyOnceAndOnlyToMatchingEffects()
    {
        var talents = new ForeverElementalShamanTalents();
        talents.Ranks["trial-by-fire"] = 2;
        var split = ForeverElementalShamanSpellbook.Create(talents, new(), 500, natureBonus: 25, fireBonus: 80);
        foreach (var key in new[] { "lightning-bolt", "chain-lightning", "flame-shock", "fire-nova" })
        {
            var power = key is "flame-shock" or "fire-nova" ? 580 : 525;
            var reference = ForeverElementalShamanSpellbook.Create(talents, new(), power);
            Assert.Equal(reference.Single(a => a.Key == key).Effects.Select(e => e.MinimumValue),
                split.Single(a => a.Key == key).Effects.Select(e => e.MinimumValue));
        }
    }

    [Fact]
    public void RevelationForcesCritOnEligibleLaunchAndCannotBeSpentByMoonfire()
    {
        var shaman = new ElementalShamanSimRequest {
            DurationSeconds = 300, TargetMaximumHealth = 10000000, BaseSpellHitPercent = 100,
            CustomPriority = ["lightning-bolt"], SpellCritPercent = 0, UseLightningOverload = false,
            Tuning = new() { LightningBoltMana = 0 }
        };
        shaman.Talents.Ranks.Clear();
        shaman.Character.BaseStats.Set("intellect", 0);
        shaman.Character.Equipment.Items = [new() { SlotKey = "main-hand", ItemId = 18048, ItemKey = "18048", EnchantSpellId = 1248805 }];
        var run = new ElementalShamanSimRunner().Run(shaman).Run;
        Assert.True(run.CustomMetrics["revelation-spent"] > 0);
        Assert.Equal(run.CustomMetrics["revelation-spent"],
            (decimal)run.Timeline.Count(e => e.Type == CombatEventType.Damage && e.IsCritical));

        var druid = new BalanceDruidSimRequest {
            DurationSeconds = 600, TargetMaximumHealth = 10000000, BaseSpellHitPercent = 100,
            CustomPriority = ["moonfire"], SpellCritPercent = 0, Tuning = new() { MoonfireMana = 0 }
        };
        druid.Character.Equipment.Items = [new() { SlotKey = "main-hand", ItemId = 2243, ItemKey = "2243", EnchantSpellId = 1248805 }];
        var result = new BalanceDruidSimRunner().Run(druid).Run;
        Assert.True(result.CustomMetrics["revelation-procs"] > 0);
        Assert.Equal(0m, result.CustomMetrics["revelation-spent"]);
    }

    [Fact]
    public void PossessionScalesOnlyBossTicksInsideWindowAndPauseDefersChannel()
    {
        var request = new BalanceDruidSimRequest {
            DurationSeconds = 15, UseHurricane = true, HurricaneAtSeconds = 0,
            CustomPriority = ["hurricane"], AdditionalTargets = 1, BaseSpellHitPercent = 100,
            RotationPauses = [new(0, 2)]
        };
        var runner = new BalanceDruidSimRunner();
        var before = runner.Run(request).Run.Timeline.Where(e => e.Type == CombatEventType.Damage).ToArray();
        request.DamageWindows = [new() { SpellId = 1287664, Start = 4, End = 7 }];
        var after = runner.Run(request).Run.Timeline.Where(e => e.Type == CombatEventType.Damage).ToArray();
        Assert.Equal(3m, after.First().TimeSeconds);
        Assert.Equal(3, after.Count(e => e.TargetActorKey == "target" && e.TimeSeconds is >= 4 and < 7));
        Assert.Contains(after, e => e.TargetActorKey == "target-1");
        Assert.Equal(before.Select(e => e.Amount * (e.TargetActorKey == "target" &&
            e.TimeSeconds is >= 4 and < 7 ? 1.2m : 1m)), after.Select(e => e.Amount));
    }
}
