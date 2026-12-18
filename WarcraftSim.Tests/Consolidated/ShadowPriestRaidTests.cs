using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Controllers;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ShadowPriestRaidTests
{
    private static ShadowPriestSimRequest Profile()
    {
        var request = ShadowPriestRaidBuild.Create();
        request.DurationSeconds = 14m;
        request.Seed = 41001;
        request.BaseSpellHitPercent = 100m;
        request.SpellCritOverridePercent = 0m;
        return request;
    }

    [Fact]
    public void RaidDefaultsRequireExactTierSpendingAndParents()
    {
        var controller = new ShadowPriestSimController();
        var request = Assert.IsType<ShadowPriestSimRequest>(Assert.IsType<OkObjectResult>(
            controller.Defaults(raid: true).Result).Value);
        Assert.True(request.UseRaidRotation);
        Assert.Equal(51, request.Talents.Ranks.Values.Sum());
        ShadowPriestRaidBuild.Validate(request.Talents);
        request.Talents.Ranks.Remove("vampiric-embrace");
        request.Talents.Ranks["improved-mind-blast"]++;
        Assert.Throws<ArgumentException>(() => ShadowPriestSimRunner.Preview(request));
        var invalid = Profile();
        invalid.Talents.Ranks["twin-disciplines"]--;
        invalid.Talents.Ranks["mental-strength"]++;
        Assert.Throws<ArgumentException>(() => ShadowPriestSimRunner.Preview(invalid));
        var totals = Profile();
        totals.Talents.HolyPointsSpent = 2;
        Assert.Throws<ArgumentException>(() => ShadowPriestSimRunner.Preview(totals));
    }

    [Fact]
    public void PrecastAndInnerFocusPreserveTheFollowingBlastCostAndCastTime()
    {
        var result = new ShadowPriestSimRunner().Run(Profile());
        Assert.Equal(6221m, result.MaximumMana);
        var events = result.Run.Timeline;
        var open = events.Where(e => e.Type == CombatEventType.AbilityCastStarted).Take(8);
        Assert.Equal(new (decimal, string)[]
        {
            (0m, "mind-blast"), (0m, "shadow-word-pain"), (1.5m, "devouring-plague"),
            (3m, "shadow-word-death"), (4.5m, "inner-focus"), (4.5m, "mind-flay"),
            (7.5m, "mind-blast"), (9m, "mind-flay")
        }, open.Select(e => (Math.Round(e.TimeSeconds, 4), e.AbilityKey!)));
        var costs = events.Where(e => e.Type == CombatEventType.ResourceChanged && e.ResourceKey == "mana").ToList();
        Assert.Equal(new decimal[] { -175, -235, -246.25m, -170, 0, -175, -102.5m },
            costs.Take(7).Select(e => e.Amount!.Value));
        Assert.Equal(9m, Math.Round(costs[5].TimeSeconds, 4));
        Assert.Equal(7.5m, Math.Round(events.Single(e => e.AbilityKey == "inner-focus" &&
            e.Type == CombatEventType.AuraRemoved).TimeSeconds, 4));
    }

    [Fact]
    public void TwinDisciplinesScalesPeriodicDamageAndFlayButNotBlast()
    {
        var request = Profile();
        request.UseInnerFocus = false;
        var result = new ShadowPriestSimRunner().Run(request);
        var damage = result.Run.Timeline.Where(e => e.Type == CombatEventType.Damage);
        Assert.Equal(790.5m * 1.21m * 1.1m, damage.First(e => e.AbilityKey == "mind-blast").Amount);
        Assert.Equal(267m * 1.05m * 1.21m * 1.1m * 1.09m, damage.First(e => e.AbilityKey == "shadow-word-pain").Amount);
        Assert.Equal(246.9m * 1.05m * 1.21m * 1.1m * 1.15m, damage.First(e => e.AbilityKey == "mind-flay").Amount);
    }

    [Fact]
    public void FocusRecoveryStartsAtChannelCompletion()
    {
        var request = Profile();
        request.DurationSeconds = 188;
        request.Character.BaseStats.Values["mp5"] = 600;
        request.UseDevouringPlague = request.UseShadowWordPain = request.UseMindBlast = false;
        request.UseShadowWordDeathOnCooldown = request.UseShadowWordDeathExecute = false;
        var result = new ShadowPriestSimRunner().Run(request);
        Assert.Equal(new decimal[] { 0m, 183m }, result.Run.Timeline
            .Where(e => e.Type == CombatEventType.AbilityCastStarted && e.AbilityKey == "inner-focus")
            .Select(e => e.TimeSeconds));
    }

    [Fact]
    public void MentalStrengthRoundsIntellectBeforeManaAndCrit()
    {
        var request = ShadowPriestRaidBuild.Create();
        var result = ShadowPriestSimRunner.Preview(request);
        Assert.Equal(343m, result.EffectiveStats.Get("intellect"));
        Assert.Equal(6221m, result.MaximumMana);
        Assert.Equal(10.5624m, result.EffectiveStats.Get("spell-critical-chance-percent"));
    }

    [Fact]
    public void DarkInspirationAddsThirtySpiritForTenSecondsAtTwoHundredSpirit()
    {
        var request = Profile();
        request.UseMindFlay = request.UseDevouringPlague = request.UseShadowWordPain = false;
        request.UseShadowWordDeathOnCooldown = request.UseShadowWordDeathExecute = false;
        request.Tuning.MindBlastCooldownSeconds = 30;
        request.Character.BaseStats.Values["mp5"] = 0;
        request.Tuning.MindBlastMana = 1200;
        var result = new ShadowPriestSimRunner().Run(request);
        Assert.Equal(6221m - 600m + 35m * 7.5m + 31.25m * 4m, result.EndingMana);
        Assert.Contains(result.Run.Timeline, e => e.Type == CombatEventType.AuraRemoved &&
            e.AbilityKey == "dark-inspiration" && e.TimeSeconds == 10m);
    }
}
