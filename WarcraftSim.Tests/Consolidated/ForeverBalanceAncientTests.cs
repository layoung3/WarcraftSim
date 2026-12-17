using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Druid;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverBalanceAncientTests
{
    private static BalanceDruidSimRequest Build() => new()
    {
        Talents = BalanceTalentTree71427.CreatePreset(),
        DurationSeconds = 16.2m, BaseSpellHitPercent = 100m,
        UseInnervate = false, MajorManaPotionCharges = 0
    };

    [Fact]
    public void SwarmingIdolAddsTheEighthTickSeenWithNaturesSplendor()
    {
        var request = Build();
        request.UseOmenOfClarity = false;
        request.CustomPriority = ["insect-swarm"];
        var runner = new BalanceDruidSimRunner();
        var without = runner.Run(request);
        request.Character.Equipment.Items.Add(new()
        {
            ItemId = 272430, ItemKey = "swarming-idol", SlotKey = "ranged", Name = "Swarming Idol"
        });
        var withIdol = runner.Run(request);
        Assert.Equal(14m, without.Run.Timeline.Last(e => e.Type == CombatEventType.AbilityCastStarted).TimeSeconds);
        Assert.Equal(16m, withIdol.Run.Timeline.Last(e => e.Type == CombatEventType.AbilityCastStarted).TimeSeconds);
        Assert.Equal(Enumerable.Range(1, 8).Select(i => i * 2m),
            withIdol.Run.Timeline.Where(e => e.Type == CombatEventType.Damage).Select(e => e.TimeSeconds));
    }

    [Fact]
    public void MoonkinRollsOnSwarmApplicationAndRearmsAfterFiveSeconds()
    {
        var request = Build();
        Assert.Equal(5m, request.OmenProcChancePercent);
        Assert.Equal(6m, new BalanceDruidSimRequest().OmenProcChancePercent);
        request.OmenProcChancePercent = 100m;
        request.CustomPriority = ["insect-swarm", "starfire"];
        request.DurationSeconds = 8m;
        var result = new BalanceDruidSimRunner().Run(request);
        Assert.Equal(2, result.OmenProcs);
        // The second proc is pending during Starfire at 8s.
        Assert.Equal(1, result.OmenConsumed);
        request.DurationSeconds = 11m;
        Assert.Equal(2, new BalanceDruidSimRunner().Run(request).OmenConsumed);
        request.CustomPriority = ["insect-swarm"];
        var swarm = new BalanceDruidSimRunner().Run(request);
        Assert.Equal(1, swarm.OmenProcs);
        Assert.Equal(0, swarm.OmenConsumed);
    }
}
