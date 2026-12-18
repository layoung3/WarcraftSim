using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Controllers;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class FeralCatRaidTests
{
    [Fact]
    public void CatBuildValidatesAllThreeTreesAndKeepsHistoricalRequestsSeparate()
    {
        var controller = new FeralDruidSimController();
        var request = Assert.IsType<FeralDruidSimRequest>(
            Assert.IsType<OkObjectResult>(controller.Defaults(raid: true).Result).Value);
        Assert.True(request.UseRaidRotation);
        Assert.Equal(51, request.Talents.Ranks.Values.Sum());
        var preview = FeralDruidSimRunner.Preview(request);
        Assert.Equal(1231m, preview.SpellbookAttackPower);
        Assert.Equal(2614m, preview.MaximumMana);
        Assert.Equal(8m, preview.Abilities.Single(x => x.Key == "shifting-power").CooldownSeconds);
        Assert.Equal(42m, preview.Abilities.Single(x => x.Key == "shred").ResourceCosts.Single().Amount);
        request.Talents.Ranks["predatory-discipline"] = 0;
        request.Talents.Ranks["furor"]++;
        Assert.Throws<ArgumentException>(() => FeralDruidSimRunner.Preview(request));
        Assert.False(Assert.IsType<FeralDruidSimRequest>(
            Assert.IsType<OkObjectResult>(controller.Defaults().Result).Value).UseRaidRotation);
    }

    [Fact]
    public void InnervateLeavesCatAndReentryPaysOnceWithFuror()
    {
        var request = FeralCatRaidBuild.Create();
        request.Seed = 41001;
        request.CaptureTimeline = true;
        var result = new FeralDruidSimRunner().Run(request);
        var timeline = result.Run.Timeline;
        var mana = timeline.Where(e => e.Type == CombatEventType.ResourceChanged &&
            e.ResourceKey == "mana" && e.Amount < 0m).ToArray();
        Assert.Equal(-62m, Assert.Single(mana, e => e.AbilityKey == "innervate").Amount);
        var reentry = Assert.Single(mana, e => e.AbilityKey == "cat-form");
        Assert.Equal(-684m, reentry.Amount);
        Assert.Contains(timeline, e => e.AbilityKey == "furor" && e.ResourceKey == "energy" &&
            e.TimeSeconds == reentry.TimeSeconds && e.Amount < 0m);
        Assert.Equal(9, mana.Count(e => e.AbilityKey == "shifting-power"));
        Assert.Equal(0m, result.Run.CustomMetrics["feral-failed-form-shifts"]);
        Assert.Equal(51, request.Talents.Ranks.Values.Sum());
        Assert.True(result.DamageByAbility["rip"] > 0m);
    }

    [Fact]
    public void PredatoryDisciplineKeepsSurplusEnergyAndPoisedDiscountsTheFinisher()
    {
        var request = FeralCatRaidBuild.Create();
        request.DurationSeconds = 1m;
        request.UseFaerieFire = false;
        request.InitialComboPointsByTarget["target"] = 5;
        request.Tuning.MeleeHitPercent = 100m;
        request.CaptureTimeline = true;
        var result = new FeralDruidSimRunner().Run(request);
        var bite = Assert.Single(result.Run.Timeline, e => e.AbilityKey == "ferocious-bite" &&
            e.Type == CombatEventType.ResourceChanged && e.ResourceKey == "energy");
        Assert.Equal(-25m, bite.Amount);
        Assert.Equal(75m, bite.ResourceTotalAfter);
    }
}
