using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation.Engine;
using Xunit;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageCooldownTimingTests
{
    private static MageSimRequest Setup(string spec)
    {
        var request = MageSimRequest.CreatePreset(spec);
        request.DurationSeconds = 200m;
        request.TargetMaximumHealth = 10_000_000m;
        request.Character.BaseStats.Values["mana"] = 100_000m;
        request.UseEvocation = false;
        request.CaptureTimeline = true;
        return request;
    }

    private static decimal[] Casts(MageSimRequest request, string ability) =>
        new MageSimRunner().Run(request).Run.Timeline
            .Where(e => e.Type == CombatEventType.AbilityCastStarted &&
                e.SourceActorKey == "mage" && e.AbilityKey == ability && e.TimeSeconds >= 0m)
            .Select(e => e.TimeSeconds).ToArray();

    private static SoloDpsPriorityConditionRule HoldUntil(string key, decimal seconds) => new()
    {
        AbilityKey = key,
        Conditions = [new()
        {
            ConditionType = RotationConditionTypes.CurrentTimeSeconds,
            ComparisonOperator = RotationComparisonOperators.GreaterThanOrEqual,
            Value = seconds
        }]
    };

    [Theory]
    [InlineData("arcane", "arcane-power")]
    [InlineData("fire", "combustion")]
    public void AutomaticUseOnPullAndAgainAtFirstAvailableCast(string spec, string key)
    {
        var request = Setup(spec);
        request.UseArcanePower = true;
        request.UseCombustion = true;
        request.UseMissileBarrage = false;
        request.BaseSpellHitPercent = request.SpellCritPercent = 100m;
        var casts = Casts(request, key);
        Assert.Equal(2, casts.Length);
        Assert.Equal(0m, casts[0]);
        Assert.InRange(casts[1], 180m, 184m);
    }

    [Fact]
    public void ManualHoldWakesIdleRotationAndRepeatsFromActualUse()
    {
        var request = Setup("arcane");
        request.CustomPriority = ["arcane-power"];
        request.PriorityConditions = [HoldUntil("arcane-power", 12.5m)];
        Assert.Equal(new[] { 12.5m, 192.5m }, Casts(request, "arcane-power"));
    }

    [Theory]
    [InlineData(RotationComparisonOperators.Equal, 12, 12_000_000)]
    [InlineData(RotationComparisonOperators.GreaterThan, 0, 1)]
    [InlineData(RotationComparisonOperators.NotEqual, 0, 1)]
    public void IdleMageWakesOnceWhenElapsedConditionBecomesTrue(
        string comparison, int thresholdSeconds, int expectedMicroseconds)
    {
        var request = Setup("arcane");
        request.DurationSeconds = 15m;
        request.CustomPriority = ["arcane-power"];
        var rule = HoldUntil("arcane-power", thresholdSeconds);
        rule.Conditions.Single().ComparisonOperator = comparison;
        request.PriorityConditions = [rule];
        Assert.Equal(expectedMicroseconds / 1_000_000m, Assert.Single(Casts(request, "arcane-power")));
    }

    [Fact]
    public void ManualHoldDuringFireballWaitsForCompletionAndStartsCooldownThere()
    {
        var request = Setup("arcane");
        request.UseArcanePower = true;
        request.CustomPriority = ["arcane-power", "fireball"];
        request.PriorityConditions = [HoldUntil("arcane-power", 1m)];
        // Fireball takes 3s with the starting Arcane preset's five Accelerant ranks.
        Assert.Equal(new[] { 3m, 183m }, Casts(request, "arcane-power"));
    }

    [Fact]
    public void PrePullUseStillOwnsTheCooldownWhenTheManualHoldEnds()
    {
        var request = Setup("arcane");
        request.PrePullActions = [new("arcane-power", -10m)];
        request.CustomPriority = ["arcane-power"];
        request.PriorityConditions = [HoldUntil("arcane-power", 5m)];
        Assert.Equal(new[] { 170m }, Casts(request, "arcane-power"));
    }

    [Fact]
    public void ManuallyScheduledColdSnapKeepsItsOwnTenMinuteCooldown()
    {
        var request = Setup("frost");
        request.DurationSeconds = 620m;
        request.CustomPriority = ["cold-snap"];
        request.PriorityConditions = [HoldUntil("cold-snap", 10m)];
        Assert.Equal(new[] { 10m, 610m }, Casts(request, "cold-snap"));
    }
}
