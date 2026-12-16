using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverAfflictionTimingTests
{
    private static WarlockSimRequest Build()
    {
        SimulationInputTimingScope.AdditionalDelaySeconds = .08m;
        var r = WarlockSimRequest.CreatePreset("affliction");
        r.EnablePet = r.UseBaneOfAgony = r.UseSiphonLife = false;
        r.BaseSpellHitPercent = 100;
        r.SpellCritPercent = 0;
        r.DurationSeconds = 29;
        foreach (var talent in new[] { "malevolence", "nightfall", "suppression" })
            r.Talents.Ranks.Remove(talent);
        return r;
    }

    [Fact]
    public void AdaptiveRefreshAfterTickRespectsInputDelayAndManualPriorities()
    {
        var r = Build();
        var events = new WarlockSimRunner().Run(r).Run.Timeline;
        var clip = events.First(e => e.Type == CombatEventType.AbilityChannelCancelled);
        Assert.Contains(events, e => e.AbilityKey == "wrack" && e.Type == CombatEventType.Damage &&
            e.TimeSeconds == clip.TimeSeconds);
        var refresh = events.First(e => e.Type == CombatEventType.AbilityCastStarted &&
            e.AbilityKey == "corruption" && e.TimeSeconds > 0);
        Assert.InRange(refresh.TimeSeconds, 18m, 19m);
        Assert.Equal(.08m, refresh.TimeSeconds - clip.TimeSeconds);
        foreach (var manual in new[] { false, true })
        {
            r = Build();
            r.ClipWrackForDots = manual;
            if (manual) r.CustomPriority = ["corruption", "wrack"];
            Assert.DoesNotContain(new WarlockSimRunner().Run(r).Run.Timeline,
                e => e.Type == CombatEventType.AbilityChannelCancelled);
        }
    }

    [Fact]
    public void MissCostsOneGlobalAndSchedulesNoDamageTicks()
    {
        var r = Build();
        r.CustomPriority = ["wrack"];
        r.BaseSpellHitPercent = 0;
        r.DurationSeconds = 5;
        var events = new WarlockSimRunner().Run(r).Run.Timeline;
        var attempts = events.Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "wrack").ToArray();
        Assert.Equal(4, attempts.Length);
        Assert.Equal(1.58m, attempts[1].TimeSeconds);
        Assert.All(attempts, e => { Assert.Equal("miss", e.ResultKey); Assert.False(e.IsChannelTick); });
    }

    [Fact]
    public void PurgingExpiresDuringChannelAndRequiresElemental()
    {
        decimal[] Ticks(string enemy)
        {
            var r = Build();
            r.Character.Equipment.EnemyType = enemy;
            r.ElementalPurgingPrePullSeconds = 297;
            r.CustomPriority = ["wrack"];
            return new WarlockSimRunner().Run(r).Run.Timeline.Where(e =>
                e.Type == CombatEventType.Damage && e.IsChannelTick).Take(4).Select(e => e.Amount!.Value).ToArray();
        }
        var ticks = Ticks("elemental");
        Assert.Equal(105m * .2002m * 1.1m, ticks[1] - ticks[2]);
        Assert.All(Ticks("humanoid"), tick => Assert.Equal(ticks[2], tick));
    }

    [Fact]
    public void PossessionModifiesOnlyPrimaryBossTicksDuringWindow()
    {
        var r = Build();
        r.CustomPriority = ["wrack"];
        r.SoloEncounter = new() { Enabled = true, DamageWindows = [
            new() { SpellId = 1287664, Start = 2, End = 3 }] };
        var ticks = new WarlockSimRunner().Run(r).Run.Timeline.Where(e =>
            e.Type == CombatEventType.Damage && e.IsChannelTick).Take(3).ToArray();
        Assert.Equal(ticks[0].Amount * 1.20m, ticks[1].Amount);
        Assert.Equal(ticks[0].Amount, ticks[2].Amount);
    }

    [Fact]
    public void SpellstoneShortensGlobalAndIncreasesShadowDamage()
    {
        var r = Build();
        r.UseMajorSpellstone = true;
        var events = new WarlockSimRunner().Run(r).Run.Timeline;
        Assert.Equal(1.5m / 1.02m + .08m, events.First(e => e.Type == CombatEventType.AbilityCastStarted &&
            e.AbilityKey == "wrack").TimeSeconds);
        Assert.Equal((60.2m + 221m * .2002m) * 1.1m, events.First(e => e.Type == CombatEventType.Damage &&
            e.AbilityKey == "wrack").Amount);
    }
}
