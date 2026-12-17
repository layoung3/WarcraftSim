using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Controllers;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverShadowOffenseTests
{
    [Fact]
    public void SoloPresetMatchesTheSustainedShadowOpenerAndPaidCosts()
    {
        var defaults = new ShadowPriestSimController().Defaults();
        var request = Assert.IsType<ShadowPriestSimRequest>(Assert.IsType<OkObjectResult>(defaults.Result).Value);
        request.BaseSpellHitPercent = 100m;
        request.DurationSeconds = 9.1m;
        var result = new ShadowPriestSimRunner().Run(request);
        var debits = result.Run.Timeline.Where(e => e.Type == CombatEventType.ResourceChanged &&
            e.ResourceKey == "mana" && e.Amount < 0m).Take(5).ToArray();
        Assert.Equal(new[] { "shadow-word-pain", "devouring-plague", "mind-blast", "shadow-word-death", "mind-flay" },
            debits.Select(e => e.AbilityKey));
        Assert.Equal(new[] { -235m, -246.25m, -175m, -170m, -102.5m }, debits.Select(e => e.Amount!.Value));
    }

    [Fact]
    public void SustainedDeathWaitsRatherThanSpendingTheLastHealth()
    {
        var request = Setup();
        request.UseMindBlast = false;
        request.UseShadowWordDeathOnCooldown = true;
        request.DurationSeconds = 60m;
        var result = new ShadowPriestSimRunner().Run(request);
        Assert.False(result.PriestDied);
        Assert.Equal(350m, result.EndingHealth);
        Assert.Equal(3, result.Run.Timeline.Count(e => e.Type == CombatEventType.AbilityCastStarted &&
            e.AbilityKey == "shadow-word-death"));
    }

    [Fact]
    public void MindBlastCooldownBeginsAfterTheCastFinishes()
    {
        var request = Setup();
        request.DurationSeconds = 15m;
        var run = new ShadowPriestSimRunner().Run(request);
        var starts = run.Run.Timeline.Where(e => e.Type == CombatEventType.AbilityCastStarted &&
            e.AbilityKey == "mind-blast").Select(e => e.TimeSeconds);
        Assert.Equal(new[] { 0m, 7m, 14m }, starts);
    }

    private static ShadowPriestSimRequest Setup()
    {
        var request = new ShadowPriestSimRequest {
            DurationSeconds = 3.1m, BaseSpellHitPercent = 100m,
            UseVampiricEmbrace = false, UseDevouringPlague = false,
            UseShadowWordPain = false, UseMindFlay = false
        };
        request.Talents.Ranks["shadow-weaving"] = 0;
        request.Talents.Ranks["shadow-focus"] = 0;
        return request;
    }

    [Fact]
    public void HitRatingAndSpellHitAffectThePreviewAndActualRollExactlyOnce()
    {
        var request = Setup();
        request.BaseSpellHitPercent = 0m;
        request.Character.BaseStats.Set("spell-hit-percent", 4m);
        request.Character.BaseStats.Set("spell-hit-chance-percent", 3m);
        request.Character.BaseStats.Set("hit-rating", 20m);
        Assert.Equal(9m, ShadowPriestSimRunner.Preview(request).EffectiveStats.Get("spell-hit-chance-percent"));
        request.Seed = Enumerable.Range(1,10000).First(seed => new Random(seed).NextDouble() is >= .07 and < .09);
        var runner = new ShadowPriestSimRunner();
        Assert.True(runner.Run(request).DamageDone > 0m);
        request.Character.BaseStats.Set("hit-rating", 0m);
        Assert.Equal(0m, runner.Run(request).DamageDone);
    }

    [Fact]
    public void OffensiveCritIgnoresHealingOnlyBonus()
    {
        var request = Setup();
        var stats = request.Character.BaseStats;
        stats.Set("intellect", 0m);
        stats.Set("critical-strike-rating", 28m);
        stats.Set("spell-critical-chance-percent", 3m);
        stats.Set("healing-crit-chance-percent", 95m);
        Assert.Equal(5m, ShadowPriestSimRunner.Preview(request).EffectiveStats.Get("spell-critical-chance-percent"));
        var runner = new ShadowPriestSimRunner();
        var result = runner.Run(request);
        Assert.Equal(5m, result.SpellCritPercent);
        stats.Set("healing-crit-chance-percent", 0m);
        Assert.Equal(result.DamageDone, runner.Run(request).DamageDone);
    }

    [Theory]
    [InlineData("mind-blast",false)]
    [InlineData("mind-flay",false)]
    [InlineData("shadow-word-pain",true)]
    [InlineData("devouring-plague",true)]
    public void DeliverySpecificCritSeparatesDotsFromChannelTicks(string key, bool periodic)
    {
        var request = Setup();
        request.UseMindBlast = key == "mind-blast";
        request.UseMindFlay = key == "mind-flay";
        request.UseShadowWordPain = key == "shadow-word-pain";
        request.UseDevouringPlague = key == "devouring-plague";
        request.SpellCritOverridePercent = 0m;
        foreach (var applyPeriodic in new[]{false,true})
        {
            request.Character.BaseStats.Set("periodic-spell-critical-chance-percent", applyPeriodic ? 100m : 0m);
            request.Character.BaseStats.Set("non-periodic-spell-critical-chance-percent", applyPeriodic ? 0m : 100m);
            var sim = new ShadowPriestSimRunner().Run(request);
            var hits = sim.Run.Timeline.Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == key).ToArray();
            Assert.Equal(key == "mind-flay" ? 3 : 1, hits.Length);
            Assert.All(hits, e => Assert.Equal(periodic == applyPeriodic, e.IsCritical));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DoTsYieldToBlastWhenTheFirstTickCannotLand(bool pain)
    {
        var request = Setup();
        request.UseShadowWordPain = pain;
        request.UseDevouringPlague = !pain;
        var dot = pain ? "shadow-word-pain" : "devouring-plague";
        var runner = new ShadowPriestSimRunner();
        request.DurationSeconds = 3m;
        var shortRun = runner.Run(request);
        Assert.Contains(shortRun.Run.Timeline, e => e.Type == CombatEventType.Damage && e.AbilityKey == "mind-blast");
        Assert.DoesNotContain(shortRun.Run.Timeline, e => e.Type == CombatEventType.AbilityCastStarted && e.AbilityKey == dot);
        request.DurationSeconds = 3.01m;
        Assert.Contains(runner.Run(request).Run.Timeline, e => e.Type == CombatEventType.Damage && e.AbilityKey == dot);
    }
}
