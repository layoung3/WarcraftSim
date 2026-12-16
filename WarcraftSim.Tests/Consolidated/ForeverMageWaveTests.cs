using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageWaveTests
{
    private static MageSimRequest Setup()
    {
        var r = MageSimRequest.CreatePreset("arcane");
        r.InputLatencyMs = 0;
        r.BaseSpellHitPercent = 100;
        r.DurationSeconds = 45;
        r.Character.BaseStats.Set("intellect", 3000);
        r.CustomPriority = ["scorch"];
        r.SoloEncounter = new() { Enabled = true };
        foreach (var (start, count) in new[] { (3, 5), (16, 8), (30, 10) })
            for (var i = 0; i < count; i++)
                r.SoloEncounter.AddWindows.Add(new() {
                    TargetKey = $"target-{++r.AdditionalTargets}",
                    SpawnTimeSeconds = start, DespawnTimeSeconds = start + 10,
                    MageAoe = new() { Mode = start == 3 ? "skip" : "priority",
                        Priority = ["arcane-explosion"], ExcludeBoss = true,
                        DelaySeconds = 2, StopEarlySeconds = 2 }
                });
        return r;
    }

    [Fact]
    public void SkipsWaveOneThenHitsOnlyEightAndTenAddsWithinSelectedIntervals()
    {
        var events = new MageSimRunner().Run(Setup()).Run.Timeline;
        var hits = events.Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "arcane-explosion").ToArray();
        Assert.Contains(events, e => e.Type == CombatEventType.Damage && e.AbilityKey == "scorch" &&
            e.TargetActorKey == "target" && e.TimeSeconds is >= 3 and < 13);
        Assert.Contains(hits, e => e.TimeSeconds < 24);
        Assert.Contains(hits, e => e.TimeSeconds >= 32);
        foreach (var cast in hits.GroupBy(e => e.TimeSeconds))
        {
            Assert.True(cast.Key is >= 18 and < 24 or >= 32 and < 38);
            var expected = cast.Key < 24 ? Enumerable.Range(6, 8) : Enumerable.Range(14, 10);
            Assert.Equal(expected.Select(i => $"target-{i}").Order(), cast.Select(e => e.TargetActorKey).Order());
        }
    }

    [Fact]
    public void SpellPriorityFallsThroughOnCooldownAndCanIncludeBoss()
    {
        var r = Setup();
        foreach (var add in r.SoloEncounter!.AddWindows)
        {
            add.MageAoe!.Priority = ["frost-nova", "arcane-explosion"];
            add.MageAoe.ExcludeBoss = false;
        }
        var events = new MageSimRunner().Run(r).Run.Timeline;
        var casts = events.Where(e => e.Type == CombatEventType.AbilityCastStarted &&
            e.TimeSeconds is >= 18 and < 24).ToList();
        Assert.Equal("frost-nova", casts.First().AbilityKey);
        Assert.Equal("arcane-explosion", casts[1].AbilityKey);
        Assert.Contains(events, e => e.Type == CombatEventType.Damage &&
            e.TargetActorKey == "target" && e.AbilityKey == "arcane-explosion");
    }

    [Fact]
    public void NormalRotationChecksGroundEffectOnInRangeAddThenReturnsToBoss()
    {
        var r = Setup();
        r.CustomPriority = ["flamestrike", "arcane-explosion", "scorch"];
        foreach (var add in r.SoloEncounter.AddWindows)
        {
            add.MageAoe!.Mode = "auto";
            add.MageAoe.DelaySeconds = 0;
            add.MageAoe.StopEarlySeconds = 0;
        }
        var events = new MageSimRunner().Run(r).Run.Timeline;
        var second = events.Where(e => e.Type == CombatEventType.Damage &&
            e.TimeSeconds is >= 16 and < 26).ToList();
        Assert.Contains(second, e => e.AbilityKey == "flamestrike" && e.TargetActorKey == "target-6");
        Assert.Contains(second, e => e.AbilityKey == "arcane-explosion" && e.TargetActorKey == "target-6");
        Assert.DoesNotContain(second, e => e.TargetActorKey == "target" && !e.IsPeriodic);
        Assert.DoesNotContain(events, e => e.TimeSeconds is >= 37 and < 40 &&
            e.Type == CombatEventType.AbilityCastStarted && e.AbilityKey == "flamestrike");
        Assert.Contains(events, e => e.TimeSeconds >= 40 && e.Type == CombatEventType.Damage && e.TargetActorKey == "target");
    }

    [Theory]
    [InlineData("fireball", 0)]
    [InlineData("arcane-explosion", 8)]
    [InlineData("blast-wave", 0)]
    public void RejectsInvalidPriorityOrEmptyTiming(string spell, int delay)
    {
        var r = Setup();
        var plan = r.SoloEncounter!.AddWindows.Last().MageAoe!;
        plan.Priority = [spell];
        plan.DelaySeconds = delay;
        Assert.Throws<ArgumentException>(() => new MageSimRunner().Run(r));
    }
}
