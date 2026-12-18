using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Controllers;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class BalanceRaidRotationTests
{
    private static BalanceDruidSimRequest Raid()
    {
        var defaults = new BalanceDruidSimController().Defaults(raid: true);
        var request = Assert.IsType<BalanceDruidSimRequest>(Assert.IsType<OkObjectResult>(defaults.Result).Value);
        request.MajorManaPotionCharges = 0;
        request.UseOmenOfClarity = false;
        request.SpellCritPercent = 100m;
        request.Seed = 41001;
        request.ConserveManaForEncounter = false;
        return request;
    }

    [Fact]
    public void RaidBuildHasExactTreeBudgetsAndRejectsIllegalRedistribution()
    {
        var request = Raid();
        Assert.Equal((33, 0, 18), (request.Talents.BalancePointsSpent, request.Talents.FeralPointsSpent,
            request.Talents.RestorationPointsSpent));
        Assert.Equal(51, request.Talents.Ranks.Values.Sum());
        Assert.True(request.UseRaidRotation);
        request.Talents.Validate();
        request.Talents.Ranks["reflection"]--;
        request.Talents.Ranks["dreamstate"]++;
        Assert.Throws<ArgumentException>(() => new BalanceDruidSimRunner().Run(request));
    }

    [Fact]
    public void LandedWrathGrantsEclipseAtReleaseButGraceWaitsForImpact()
    {
        var request = Raid();
        request.DurationSeconds = 4.1m;
        request.BaseSpellHitPercent = 100;
        request.UseInsectSwarm = request.UseMoonfire = false;
        var result = new BalanceDruidSimRunner().Run(request);
        var timeline = result.Run.Timeline;
        Assert.Equal(2, result.EclipseChargesGenerated);
        Assert.Equal(1, result.EclipseEmpoweredStarfires);
        Assert.Equal(1.5m, timeline.First(e => e.Type == CombatEventType.AbilityCastStarted &&
            e.AbilityKey == "starfire").TimeSeconds);
        Assert.Equal(2.5m, timeline.First(e => e.Type == CombatEventType.Damage &&
            e.AbilityKey == "wrath").TimeSeconds);
        Assert.Equal(4m, timeline.First(e => e.Type == CombatEventType.AbilityCastCompleted &&
            e.AbilityKey == "starfire").TimeSeconds);
        request.DurationSeconds = 2m;
        var beforeImpact = new BalanceDruidSimRunner().Run(request);
        Assert.Equal(2, beforeImpact.EclipseChargesGenerated);
        Assert.Equal(0, beforeImpact.DamageDone);
        Assert.Equal(0, beforeImpact.NaturesGraceProcs);
    }

    [Fact]
    public void UncappedWrathCannotQueueStarfireUsingChargesNotYetGranted()
    {
        var request = Raid();
        request.DurationSeconds = 7m;
        request.BaseSpellHitPercent = 95;
        request.UseInsectSwarm = request.UseMoonfire = false;
        var result = new BalanceDruidSimRunner().Run(request);
        Assert.Equal(new[] { "wrath", "wrath", "starfire" }, result.Run.Timeline
            .Where(e => e.Type == CombatEventType.AbilityCastStarted).Take(3).Select(e => e.AbilityKey));
    }

    [Theory]
    [InlineData(true, 500)]
    [InlineData(false, 100)]
    public void CurrentInnervateAlsoScalesFlatManaRegeneration(bool current, int bonusMana)
    {
        var request = current ? Raid() : new BalanceDruidSimRequest();
        request.CustomPriority = ["innervate"];
        request.StartingManaPercent = 20;
        request.MajorManaPotionCharges = 0;
        request.InnervateAtSeconds = 0;
        request.DurationSeconds = 5;
        var runner = new BalanceDruidSimRunner();
        request.Character.BaseStats.Set("mp5", 0);
        var baseline = runner.Run(request);
        request.Character.BaseStats.Set("mp5", 100);
        var supported = runner.Run(request);
        Assert.Equal(bonusMana, supported.EndingMana - baseline.EndingMana);
        var debit = Assert.Single(supported.Run.Timeline, e => e.Type == CombatEventType.ResourceChanged &&
            e.AbilityKey == "innervate" && e.Amount < 0);
        Assert.Equal(-62m, debit.Amount);
    }
}
