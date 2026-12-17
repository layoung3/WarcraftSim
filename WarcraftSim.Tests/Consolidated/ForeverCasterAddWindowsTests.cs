using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverCasterAddWindowsTests
{
    private static SoloDpsAddWindow Add(int id, decimal spawn, decimal end, int group = 0) =>
        new() { TargetKey = $"target-{id}", SpawnTimeSeconds = spawn, DespawnTimeSeconds = end, CleaveGroup = group };

    [Fact]
    public void HurricaneRechecksEachTickAndOnlyChannelsOnceWhenScheduled()
    {
        var request = new BalanceDruidSimRequest {
            DurationSeconds = 18, BaseSpellHitPercent = 100, UseHurricane = true,
            CustomPriority = ["hurricane"], HurricaneAtSeconds = 1,
            AddWindows = [Add(1, 3.5m, 7.5m), Add(2, 0, 18, 1), Add(3, 7.5m, 10.5m)]
        };
        var events = new BalanceDruidSimRunner().Run(request).Run.Timeline;
        var start = Assert.Single(events, e => e.Type == CombatEventType.AbilityCastStarted &&
            e.AbilityKey == "hurricane");
        Assert.Equal(1m, start.TimeSeconds);
        var hits = events.Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "hurricane-secondary");
        Assert.Equal(new decimal[] { 4, 5, 6, 7 }, hits.Where(e => e.TargetActorKey == "target-1").Select(e => e.TimeSeconds));
        Assert.Equal(new decimal[] { 8, 9, 10 }, hits.Where(e => e.TargetActorKey == "target-3").Select(e => e.TimeSeconds));
        Assert.DoesNotContain(hits, e => e.TargetActorKey == "target-2");
    }

    [Fact]
    public void ChainUsesOnlyAvailableEnemiesInTheBossPack()
    {
        var request = new ElementalShamanSimRequest {
            DurationSeconds = 25, BaseSpellHitPercent = 100, CustomPriority = ["chain-lightning"],
            TargetCount = 3, UseLightningOverload = false, Tuning = new() { ChainLightningMana = 0 },
            AddWindows = [Add(1, 4, 10), Add(2, 1, 24, 1), Add(3, 13, 20)]
        };
        var events = new ElementalShamanSimRunner().Run(request).Run.Timeline;
        var hits = events.Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "chain-lightning");
        Assert.Equal(new[] { "target-1", "target-3" }, hits.Where(e => e.TargetActorKey != "target").Select(e => e.TargetActorKey));
        Assert.DoesNotContain(events, e => e.Type == CombatEventType.AbilityCastStarted && e.TimeSeconds < 4);
    }

    [Fact]
    public void MagmaEnablesNovaAndRechecksNearbyEnemiesWithoutReplacingTheTotem()
    {
        var request = new ElementalShamanSimRequest {
            DurationSeconds = 39, BaseSpellHitPercent = 100, CustomPriority = ["magma-totem", "fire-nova"],
            AddWindows = [Add(1, 3, 7), Add(2, 1, 38, 1), Add(3, 33, 37)]
        };
        request.Talents.Ranks = new() { ["trial-by-fire"] = 2, ["call-of-flame"] = 3 };
        request.Character.Equipment = new();
        request.Character.Buffs = new();
        request.Character.BaseStats.Set("spell-power", 600);
        var result = new ElementalShamanSimRunner().Run(request);
        var events = result.Run.Timeline;
        Assert.Single(events, e => e.Type == CombatEventType.AbilityCastStarted && e.AbilityKey == "magma-totem");
        Assert.Contains(events, e => e.Type == CombatEventType.Damage && e.AbilityKey == "fire-nova");
        var hits = events.Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "magma-totem-secondary").ToArray();
        Assert.Equal(new decimal[] { 4, 6, 34, 36 }, hits.Select(e => e.TimeSeconds));
        Assert.DoesNotContain(hits, e => e.TargetActorKey == "target-2");
        Assert.All(hits.Where(e => !e.IsCritical), e => Assert.Equal((73m + 600m * .033m) * 1.15m, e.Amount));
    }

    [Fact]
    public void IsolatedTimedAddsLeaveSingleTargetChainAndDamageUnchanged()
    {
        var runner = new ElementalShamanSimRunner();
        var request = new ElementalShamanSimRequest {
            DurationSeconds = 60, UseFireNova = false, BaseSpellHitPercent = 100,
            UseChainLightning = true, UseLightningOverload = true,
            Tuning = new() { ChainLightningMana = 0, LightningBoltMana = 0 }
        };
        var control = runner.Run(request);
        request.AddWindows = [Add(1, 7, 59, 1), Add(2, 8, 59, 2), Add(3, 38, 51, 3)];
        var timed = runner.Run(request);
        Assert.Contains(timed.Run.Timeline, e => e.Type == CombatEventType.Damage && e.AbilityKey == "chain-lightning");
        Assert.DoesNotContain(timed.Run.Timeline, e => e.Type == CombatEventType.Damage && e.TargetActorKey != "target");
        Assert.Equal(control.DamageDone, timed.DamageDone);
    }

    [Fact]
    public void DuplicateIdentitiesAndOutOfFightWindowsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new ElementalShamanSimRunner().Run(new() {
            AddWindows = [Add(1, 0, 5), Add(1, 7, 9)] }));
        Assert.Throws<ArgumentException>(() => new BalanceDruidSimRunner().Run(new() {
            DurationSeconds = 15, AddWindows = [Add(1, 7, 16)] }));
    }
}
