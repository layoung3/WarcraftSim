using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverBattalionTests
{
    private static SoloDpsEncounterScript Schedule() => new()
    {
        Enabled = true,
        BossWindows = [
            new() { Boss=1, Name="Vaelorian", Start=0, End=10 },
            new() { Boss=2, Name="Basaltus", Start=3, End=17, CleaveFrom=6 },
            new() { Boss=3, Name="Astraea", Start=20, End=26 },
            new() { Boss=1, Name="Vaelorian", Start=24, End=35 }
        ]
    };

    [Fact]
    public void MageCleaveOnlyDuringSelectedOverlap()
    {
        var r = MageSimRequest.CreatePreset("arcane");
        r.Character.BaseStats.Set("intellect",3000);
        r.CustomPriority = ["arcane-explosion"];
        r.SoloEncounter = Schedule();
        r.DurationSeconds = 35;
        var hits = new MageSimRunner().Run(r).Run.Timeline
            .Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "arcane-explosion").ToArray();
        Assert.Contains(hits,e => e.TimeSeconds is >= 6 and < 10);
        Assert.Contains(hits,e => e.TimeSeconds >= 26);
        Assert.DoesNotContain(hits,e => e.TimeSeconds is >= 17 and < 20);
        foreach (var cast in hits.GroupBy(e => e.TimeSeconds))
        {
            string[] targets = cast.Key switch
            {
                < 6 => ["target"],
                < 10 => ["boss-2","target"],
                < 17 => ["boss-2"],
                < 26 => ["boss-3"],
                _ => ["target"]
            };
            Assert.Equal(targets,cast.Select(e => e.TargetActorKey).Order());
        }
    }

    [Fact]
    public void WarlockSwapsAfterGapsAndNeverTransfersInflightDamage()
    {
        var r = WarlockSimRequest.CreatePreset("affliction");
        r.CustomPriority = ["shadow-bolt"];
        r.Character.BaseStats.Set("intellect",3000);
        r.SoloEncounter = Schedule();
        r.DurationSeconds = 35;
        var events = new WarlockSimRunner().Run(r).Run.Timeline;
        var hits = events.Where(e=>e.Type==CombatEventType.Damage && e.AbilityKey=="shadow-bolt").ToArray();
        Assert.Contains(hits,e=>e.TargetActorKey=="boss-2");
        Assert.Contains(hits,e=>e.TargetActorKey=="boss-3");
        Assert.Contains(hits,e=>e.TargetActorKey=="target" && e.TimeSeconds>=26);
        Assert.All(hits,e=>Assert.True(e.TimeSeconds switch {
            <10 => e.TargetActorKey=="target", <17 => e.TargetActorKey=="boss-2",
            <20 => false, <26 => e.TargetActorKey=="boss-3", _ => e.TargetActorKey=="target"
        }));
    }

    [Fact]
    public void SameBossCannotHaveOverlappingWindows()
    {
        var r = MageSimRequest.CreatePreset("fire");
        r.SoloEncounter = Schedule();
        r.SoloEncounter.BossWindows.Last().Start = 7;
        Assert.Throws<ArgumentException>(() => new MageSimRunner().Run(r));
    }
}
