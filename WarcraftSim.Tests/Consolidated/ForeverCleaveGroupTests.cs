using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverCleaveGroupTests
{
    private static SoloDpsEncounterScript Split(bool warlock = false)
    {
        var script = new SoloDpsEncounterScript { Enabled = true };
        for (int i = 0; i < 12; i++)
        {
            int wave = i / 6, pack = i % 6 / 3 + 1;
            script.AddWindows.Add(new SoloDpsAddWindow
            {
                TargetKey = $"target-{i+1}", SpawnTimeSeconds = 3 + 20 * wave,
                DespawnTimeSeconds = 19 + 20 * wave, CleaveGroup = pack,
                PreferCleaveGroup = pack == wave + 1,
                MageAoe = warlock ? null : new() { Mode = "priority", Priority = ["arcane-explosion"] },
                WarlockAoe = warlock ? "rain-of-fire" : null
            });
        }
        return script;
    }

    private static MageSimRequest Mage()
    {
        var r = MageSimRequest.CreatePreset("arcane");
        r.DurationSeconds = 45;
        r.Character.BaseStats.Set("intellect", 3000);
        r.CustomPriority = ["scorch"];
        r.AdditionalTargets = 12;
        r.SoloEncounter = Split();
        return r;
    }

    private static void VerifyPacks(IEnumerable<CombatEvent> events, string spell)
    {
        var hits = events.Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == spell).ToArray();
        Assert.Contains(hits, e => e.TimeSeconds is >= 3 and < 19);
        Assert.Contains(hits, e => e.TimeSeconds is >= 23 and < 39);
        foreach (var cast in hits.GroupBy(e => e.TimeSeconds))
        {
            Assert.True(cast.Key is >= 3 and < 19 or >= 23 and < 39);
            Assert.Equal(Enumerable.Range(cast.Key < 19 ? 1 : 10, 3).Select(i => $"target-{i}").Order(),
                cast.Select(e => e.TargetActorKey).Order());
        }
    }

    [Fact]
    public void MageUsesOnePackInEachWaveAndKeepsBossForDirectCasts()
    {
        var events = new MageSimRunner().Run(Mage()).Run.Timeline;
        VerifyPacks(events, "arcane-explosion");
        Assert.Contains(events, e => e.AbilityKey == "scorch" && e.TargetActorKey == "target");
    }

    [Fact]
    public void WarlockChannelImpactsStayInOnePack()
    {
        var r = WarlockSimRequest.CreatePreset("destruction");
        r.DurationSeconds = 45;
        r.Character.BaseStats.Set("intellect", 3000);
        r.CustomPriority = ["shadow-bolt"];
        r.AdditionalTargets = 12;
        r.SoloEncounter = Split(true);
        VerifyPacks(new WarlockSimRunner().Run(r).Run.Timeline, "rain-of-fire");
    }

    [Fact]
    public void BossPackSharesDamageAndDetachedPackRemainsAvailableAfterDeparture()
    {
        var r = Mage();
        foreach (var a in r.SoloEncounter.AddWindows.Take(3))
        {
            a.CleaveGroup = 0;
            a.DespawnTimeSeconds = 10;
        }
        var groups = new MageSimRunner().Run(r).Run.Timeline
            .Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "arcane-explosion" && e.TimeSeconds < 19)
            .GroupBy(e => e.TimeSeconds).ToList();
        Assert.Contains(groups,g => g.Key < 10);
        Assert.Contains(groups,g => g.Key >= 10);
        foreach (var group in groups)
            Assert.Equal(group.Key < 10 ? ["target","target-1","target-2","target-3"] : new[]{"target-4","target-5","target-6"},
                group.Select(e => e.TargetActorKey).Order());
    }

    [Fact]
    public void InvalidGroupRejected()
    {
        var r = Mage();
        r.SoloEncounter.AddWindows[0].CleaveGroup = 33;
        Assert.Throws<ArgumentException>(() => new MageSimRunner().Run(r));
    }
}
