using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ElementalRotationTimingTests
{
    private static ElementalShamanSimRequest Chain() => new() {
        CustomPriority = ["chain-lightning"], DurationSeconds = 20,
        TargetMaximumHealth = 1000000, UseLightningOverload = false,
        Tuning = new() { ChainLightningMana = 0 }
    };

    private static decimal[] Starts(ElementalShamanSimRequest request) =>
        new ElementalShamanSimRunner().Run(request).Run.Timeline
            .Where(e => e.Type == CombatEventType.AbilityCastStarted && e.AbilityKey == "chain-lightning")
            .Select(e => e.TimeSeconds).ToArray();

    [Fact]
    public void ChainWaitsSixSecondsAfterCompletionOutsideMastery()
    {
        var request = Chain();
        Assert.Equal(new decimal[] { 0, 8, 16 }, Starts(request));
        request.CustomPriority = ["elemental-mastery", "chain-lightning"];
        var casts = Starts(request);
        Assert.True(casts.Length >= 7);
        Assert.Equal(2m, casts[1] - casts[0]);
    }

    [Fact]
    public void PauseDoesNotStopInFlightCastAndResumesAtExclusiveEnd()
    {
        var request = Chain();
        request.RotationPauses = [new(1, 10), new(10, 11)];
        var result = new ElementalShamanSimRunner().Run(request);
        Assert.Contains(result.Run.Timeline, e => e.Type == CombatEventType.AbilityCastCompleted &&
            e.AbilityKey == "chain-lightning" && e.TimeSeconds == 2);
        Assert.Equal(new decimal[] { 0, 11, 19 }, Starts(request));
    }

    [Theory]
    [InlineData(-1, 3)]
    [InlineData(1, 1)]
    [InlineData(2, 21)]
    [InlineData(4, 6)]
    public void InvalidOrOverlappingPausesAreRejected(int start, int end)
    {
        var request = Chain();
        request.RotationPauses = [new(0, 5), new(start, end)];
        Assert.Throws<ArgumentException>(() => Starts(request));
    }
}
