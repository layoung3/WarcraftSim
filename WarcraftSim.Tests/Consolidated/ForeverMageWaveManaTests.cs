using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageWaveManaTests
{
    private static MageSimRequest Setup()
    {
        var r = MageSimRequest.CreatePreset("arcane");
        r.DurationSeconds = 50;
        r.InputLatencyMs = 80;
        r.BaseSpellHitPercent = 100;
        r.SpellCritPercent = 0;
        r.StartingManaPercent = 20;
        r.CustomPriority = ["scorch"];
        r.SoloEncounter.Enabled = true;
        r.AdditionalTargets = 5;
        for (int i = 1; i <= r.AdditionalTargets; i++)
            r.SoloEncounter.AddWindows.Add(new() {
                SpawnTimeSeconds = 25, DespawnTimeSeconds = 40, TargetKey = $"target-{i}",
                MageAoe = new() { Mode = "priority", Priority = ["arcane-explosion"], ExcludeBoss = true,
                    DelaySeconds = 2, StopEarlySeconds = 1 }
            });
        return r;
    }

    private static decimal Start(MageSimResponse result) =>
        Assert.Single(result.Run.Timeline, e => e.Type == CombatEventType.AbilityChannelStarted &&
            e.AbilityKey == "evocation").TimeSeconds;

    [Fact]
    public void PlansFullChannelBeforeDelayedWaveAndIgnoresSkippedWaves()
    {
        var r = Setup();
        var runner = new MageSimRunner();
        var planned = runner.Run(r);
        Assert.InRange(Start(planned), 15m, 19m);
        Assert.Equal(27m, planned.Run.CustomMetrics["mage-evocation-wave-start"]);
        Assert.True(planned.Run.CustomMetrics["mage-wave-mana-at-27"] > 2000m);
        Assert.Contains(planned.Run.Timeline, e => e.Type == CombatEventType.Damage &&
            e.AbilityKey == "arcane-explosion" && e.TimeSeconds is >= 27m and < 39m);
        r.PlanWaveMana = false;
        Assert.Equal(0, Start(runner.Run(r)));
        r.PlanWaveMana = true;
        foreach (var add in r.SoloEncounter.AddWindows) add.MageAoe!.Mode = "skip";
        Assert.Equal(0, Start(runner.Run(r)));
    }

    [Fact]
    public void PermanentTargetsKeepNormalManaRecovery()
    {
        var r = Setup();
        foreach (var add in r.SoloEncounter.AddWindows)
        {
            add.SpawnTimeSeconds = 0;
            add.DespawnTimeSeconds = r.DurationSeconds;
            add.MageAoe = new() { Mode = "auto" };
        }
        r.CustomPriority = ["arcane-explosion"];
        Assert.Equal(0m, Start(new MageSimRunner().Run(r)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ManualTimeWinsOverLowManaAndRespectsTheInFlightCast(bool plan)
    {
        var r = Setup();
        r.PlanWaveMana = plan;
        r.EvocationAtSeconds = 1.25m;
        var result = new MageSimRunner().Run(r);
        Assert.Equal(1.58m, Start(result));
        Assert.Equal(1.25m, result.Run.CustomMetrics["mage-evocation-requested"]);
        Assert.False(result.Run.CustomMetrics.ContainsKey("mage-evocation-wave-start"));
        var gains = result.Run.Timeline.Where(e => e.AbilityKey == "evocation" &&
            e.Type == CombatEventType.ResourceChanged && e.Amount > 0m);
        Assert.Equal(new[] { 3.58m, 5.58m, 7.58m, 9.58m }, gains.Select(e => e.TimeSeconds));
    }

    [Fact]
    public void ManualCastCanOverrideWavePriorityWithoutRepeatingAfterCooldown()
    {
        var r = Setup();
        r.DurationSeconds = 550;
        r.EvocationAtSeconds = 28m;
        r.EvocationBelowManaPercent = 0;
        r.StartingManaPercent = 100;
        r.Character.BaseStats.Set("intellect", 2000m);
        Assert.InRange(Start(new MageSimRunner().Run(r)), 28m, 30m);
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(50, true)]
    [InlineData(10, false)]
    public void RejectsUnusableManualTime(int time, bool enabled)
    {
        var r = Setup();
        r.UseEvocation = enabled;
        r.EvocationAtSeconds = time;
        Assert.Throws<ArgumentException>(() => new MageSimRunner().Run(r));
    }

    [Fact]
    public void CoverageScalesOnlyGroundDamageAndFreeOnlyRequiresAProc()
    {
        var r = Setup();
        r.UseEvocation = false;
        r.StartingManaPercent = 100;
        r.Character.BaseStats.Set("intellect", 2000m);
        r.Talents.Ranks["arcane-meditation"] = 0;
        r.Talents.Ranks["arcane-concentration"] = 0;
        (decimal Direct, decimal Ground) Damage(decimal percent, bool freeOnly = false)
        {
            foreach (var add in r.SoloEncounter.AddWindows)
            {
                add.MageAoe!.Priority = ["flamestrike", "arcane-explosion"];
                add.MageAoe.FlamestrikeCoveragePercent = percent;
                add.MageAoe.FlamestrikeClearcastingOnly = freeOnly;
            }
            var hits = new MageSimRunner().Run(r).Run.Timeline.Where(e =>
                e.Type == CombatEventType.Damage && e.AbilityKey == "flamestrike").ToList();
            return (hits.Where(e => !e.IsPeriodic).Sum(e => e.Amount ?? 0),
                hits.Where(e => e.IsPeriodic).Sum(e => e.Amount ?? 0));
        }
        var full = Damage(100);
        Assert.True(full.Direct > 0 && full.Ground > 0);
        Assert.Equal((full.Direct, full.Ground / 4), Damage(25));
        Assert.Equal((0m, 0m), Damage(100, true));
        Assert.Throws<ArgumentException>(() => Damage(101));
    }

    [Fact]
    public void ExternalInnervatesUseOnlyTheirCombinedDurationAndLeaveFlatRegenAlone()
    {
        var r = Setup();
        r.UseEvocation = false;
        r.StartingManaPercent = 0;
        r.Tuning.ManaRegenPerSecond = 1;
        r.CustomPriority = ["arcane-blast"];
        r.AdditionalTargets = 0;
        r.SoloEncounter.AddWindows.Clear();
        r.DurationSeconds = 30;
        var runner = new MageSimRunner();
        var baseline = runner.Run(r);
        r.InnervateAtSeconds = [5, 0];
        var supported = runner.Run(r);
        Assert.Equal(100m, supported.EndingMana - baseline.EndingMana);
        Assert.Equal(new decimal[] {0, 5}, supported.Run.Timeline
            .Where(e => e.Type == CombatEventType.AuraApplied && e.AbilityKey == "innervate")
            .Select(e => e.TimeSeconds));
        Assert.Equal(new decimal[] {20, 25}, supported.Run.Timeline
            .Where(e => e.Type == CombatEventType.AuraRemoved && e.AbilityKey == "innervate")
            .Select(e => e.TimeSeconds));
        r.InnervateAtSeconds = [30];
        Assert.Throws<ArgumentException>(() => runner.Run(r));
    }
}
