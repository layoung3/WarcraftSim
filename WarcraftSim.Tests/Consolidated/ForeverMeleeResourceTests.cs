using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed partial class Cp175RogueClassWideExecution
{
    [Theory]
    [InlineData("slice-and-dice", 1, 15)]
    [InlineData("eviscerate", 1, 25)]
    [InlineData("eviscerate", 10, 35)]
    public void BootKnifeExpiresOrIsSpentByTheFirstFinisher(string finisher, int at, int cost)
    {
        var ranks = Subtlety25();
        ranks["boot-knife"] = 5;
        var request = Request(ranks);
        request.StartingEnergyPercent = 40;
        request.Tuning.MainHandHitPercent = 0;
        var h = new Harness(request, at + .5m);
        h.At(0, () => h.Cast("shank"));
        h.At(at, () => h.Cast(finisher));
        var result = h.Run();
        Assert.Contains(result.Timeline, e => e.AbilityKey == finisher && e.ResourceKey == "energy" && e.Amount == -cost);
        Assert.Equal(35m, h.Actor.Abilities["eviscerate"].Definition.ResourceCosts.Single().Amount);
        if (finisher == "eviscerate")
            Assert.Equal(cost * .8m, Assert.Single(result.Timeline, e => e.AbilityKey == "eviscerate-refund").Amount);
    }

    [Fact]
    public void AutomaticRogueSpendsPointsOnDirectDamageInTheLastSixSeconds()
    {
        var request = Request();
        request.DurationSeconds = 6m;
        var run = new RogueSimRunner().Run(request).Run;
        Assert.DoesNotContain(run.Timeline, e => e.AbilityKey is "slice-and-dice" or "rupture");
        Assert.Contains(run.Timeline, e => e.AbilityKey == "eviscerate" && e.Type == CombatEventType.Damage);
        Assert.Equal(30m, Book(request).Single(a => a.Key == "distract").ResourceCosts.Single().Amount);
    }
}

public sealed class ForeverMeleeResourceTests
{
    [Fact]
    public void BearPaysForChallengingRoarAndCatSkipsAnUnusableFinalShift()
    {
        var request = new FeralDruidSimRequest { CaptureTimeline = true, DurationSeconds = 1m };
        request.Talents.Ranks["shredding-attacks"] = 3;
        request.Talents.Ranks["shifting-power"] = 1;
        var abilities = FeralDruidSimRunner.Preview(request).Abilities;
        Assert.Equal(15m, abilities.Single(a => a.Key == "challenging-roar").ResourceCosts.Single().Amount);
        Assert.DoesNotContain(new FeralDruidSimRunner().Run(request).Run.Timeline, e => e.AbilityKey == "shifting-power");
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void ArmsOnlySpendsRageWhenRendCanTick(int seconds, bool expected)
    {
        var request = new WarriorSimRequest
        {
            TalentMode = "tree", StartingStance = "battle", StartingRage = 10m, DurationSeconds = seconds, Iterations = 1,
            TargetDodgePercent = 0m, TargetParryPercent = 0m, ImmediateOpeningSwing = false,
            UseRend = true, UseBloodrage = false, UseExecute = false, CaptureRepresentativeTimeline = true
        };
        var run = new ForeverWarriorSimRunner().Run(request).Batch.RepresentativeRun;
        Assert.Equal(expected, run.Timeline.Any(e => e.AbilityKey == "rend" && e.Amount == -10m));
    }
}
