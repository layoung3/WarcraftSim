using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class WarlockRaidTimingTests
{
    private static WarlockSimRequest Build(string spec, params string[] spells)
    {
        var request = WarlockSimRequest.CreatePreset(spec);
        request.CustomPriority = [.. spells];
        request.DurationSeconds = 25m;
        request.EnablePet = false;
        request.PrePullSacrificedDemon = null;
        request.BaseSpellHitPercent = 100m;
        request.UseLifeTap = false;
        request.CaptureTimeline = true;
        request.TargetMaximumHealth = 10_000_000;
        return request;
    }

    [Fact]
    public void DecimationRechargeStartsAfterSoulFireCompletes()
    {
        var request = Build("demonology", "soul-fire");
        var events = new WarlockSimRunner().Run(request).Run.Timeline;
        var first = events.First(e => e.Type == CombatEventType.AbilityCastCompleted && e.AbilityKey == "soul-fire");
        var next = events.Where(e => e.Type == CombatEventType.AbilityCastStarted && e.AbilityKey == "soul-fire").Skip(1).First();
        Assert.Equal(6m, next.TimeSeconds - first.TimeSeconds);
    }

    [Theory]
    [InlineData(0, "conflagrate")]
    [InlineData(400, "incinerate")]
    public void ConflagrateRequiresImmolateAtDecisionTime(int queueMs, string second)
    {
        var request = Build("destruction", "immolate", "conflagrate", "incinerate");
        request.SpellQueueWindowMs = queueMs;
        var casts = new WarlockSimRunner().Run(request).Run.Timeline
            .Where(e => e.Type == CombatEventType.AbilityCastStarted && e.SourceActorKey == "warlock")
            .Select(e => e.AbilityKey).ToList();
        Assert.Equal("immolate", casts[0]);
        Assert.Equal(second, casts[1]);
        Assert.Contains("conflagrate", casts);
    }
}
