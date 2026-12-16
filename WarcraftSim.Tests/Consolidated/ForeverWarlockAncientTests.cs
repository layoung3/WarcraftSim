using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverWarlockAncientTests
{
    private static WarlockSimRequest Setup(string spec)
    {
        var r = WarlockSimRequest.CreatePreset(spec);
        r.TargetMaximumHealth = 2_000_000m;
        r.BaseSpellHitPercent = 100;
        r.SpellCritPercent = 0;
        r.Talents.Ranks.Remove("malevolence");
        r.Character.BaseStats.Values["intellect"] = 0;
        r.Character.BaseStats.Values["spell-power"] = 200;
        r.PrePullSacrificedDemon = null;
        r.EnablePet = false;
        return r;
    }

    [Fact]
    public void DoomUsesShadowPowerAndOnePulsePerMinute()
    {
        var r = Setup("destruction");
        r.CustomPriority = ["bane-of-doom"];
        r.DurationSeconds = 61;
        r.ExternalModifiers.Consumables = ["elixir-of-shadow-power"];
        var pulse = Assert.Single(new WarlockSimRunner().Run(r).Run.Timeline, e =>
            e.Type == CombatEventType.Damage && e.AbilityKey == "bane-of-doom");
        Assert.Equal(60m, pulse.TimeSeconds);
        Assert.Equal(1742m + 4m * 240m, pulse.Amount);
    }

    [Fact]
    public void SpellblastingAddsOnlyThirtySecondsOfPower()
    {
        var r = Setup("destruction");
        r.CustomPriority = ["searing-pain"];
        r.DurationSeconds = 44;
        r.CombatItems.MajorSpellblastingPotionCharges = 1;
        r.CombatItems.ManaItemTimings = [new("major-spellblasting-potion", 3)];
        var hits = new WarlockSimRunner().Run(r).Run.Timeline.Where(e =>
            e.Type == CombatEventType.Damage && e.AbilityKey == "searing-pain" && !e.IsCritical).ToList();
        Assert.Equal(hits.First().Amount, hits.Last().Amount);
        var during = hits.First(e => e.TimeSeconds is > 6m and < 30m);
        Assert.Equal(47m * .429m * 1.1m, during.Amount!.Value - hits.First().Amount!.Value, 8);
    }

    [Fact]
    public void FireDemoMaintainsDotsAndWaitsForScriptedExecute()
    {
        var r = Setup("demonology");
        r.UseSearingPain = r.UseBaneOfDoom = true;
        r.StartingSoulShards = 0;
        r.SoloEncounter = new() { Enabled = true, BossHealthMilestones = [new() { TimeSeconds = 70, HealthPercent = 34 }] };
        r.ExternalModifiers.TargetDebuffs = ["judgement-of-wisdom"];
        r.ExternalModifiers.TargetDebuffMode = "maintained";
        var events = new WarlockSimRunner().Run(r).Run.Timeline;
        foreach (var key in new[] { "searing-pain", "immolate", "corruption", "bane-of-doom", "soul-fire" })
            Assert.Contains(events, e => e.Type == CombatEventType.Damage && e.AbilityKey == key);
        Assert.DoesNotContain(events, e => e.AbilityKey == "soul-fire" && e.TimeSeconds < 70);
        Assert.Contains(events, e => e.AbilityKey == "judgement-of-wisdom" && e.Amount == 59m && e.TimeSeconds > 40);
    }
}
