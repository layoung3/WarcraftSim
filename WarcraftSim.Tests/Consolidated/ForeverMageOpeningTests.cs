using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageOpeningTests
{
    private static MageSimRequest Build()
    {
        var r = MageSimRequest.CreatePreset("fire");
        r.DurationSeconds = 8;
        r.CustomPriority = ["fireball"];
        r.BaseSpellHitPercent = r.SpellCritPercent = 100;
        return r;
    }

    [Fact]
    public void OpeningCastUsesRegularRollsCostsProcsAndSubsequentTiming()
    {
        var r = Build();
        var runner = new MageSimRunner();
        var normal = runner.Run(r);
        r.PrePullSpell = "fireball";
        var opened = runner.Run(r);
        var hits = opened.Run.Timeline.Where(e => e.AbilityKey == "fireball" &&
            e.Type == CombatEventType.Damage && !e.IsPeriodic).ToList();
        var first = normal.Run.Timeline.First(e => e.AbilityKey == "fireball" &&
            e.Type == CombatEventType.Damage);
        Assert.True(first.TimeSeconds > 0);
        Assert.Equal(1.097m,hits[0].TimeSeconds);
        Assert.True(hits[0].IsCritical);
        Assert.Equal(first.Amount,hits[0].Amount);
        Assert.True(opened.IgniteDamage > 0);
        Assert.Equal(first.TimeSeconds-1.097m,opened.Run.CustomMetrics["mage-pre-pull-cast-seconds"]);
        Assert.InRange(hits[1].TimeSeconds,first.TimeSeconds,first.TimeSeconds+0.01m);
        Assert.Contains(opened.Run.Timeline, e => e.TimeSeconds == 0m &&
            e.Type == CombatEventType.ResourceChanged && e.Amount < 0m);
        Assert.Equal(opened.DamageDone,runner.Run(r).DamageDone);
        r.PrePullSpell = null;
        Assert.Equal(normal.DamageDone,runner.Run(r).DamageDone);
    }

    [Theory]
    [InlineData("arcane-missiles")]
    [InlineData("fire-blast")]
    [InlineData("pyroblast")]
    [InlineData("mana-ruby")]
    public void RejectsUnlearnedOrNonHardcasts(string spell)
    {
        var r = MageSimRequest.CreatePreset("frost");
        r.PrePullSpell = spell;
        Assert.Throws<ArgumentException>(() => new MageSimRunner().Run(r));
    }

    [Theory]
    [InlineData("fire","fireball")]
    [InlineData("fire","scorch")]
    [InlineData("fire","pyroblast")]
    [InlineData("arcane","arcane-blast")]
    [InlineData("arcane","arcane-wrath")]
    [InlineData("frost","frostbolt")]
    [InlineData("frost","frostfire-bolt")]
    public void EverySelectableOpenerLaunchesAtPullAndLandsOnce(string preset, string spell)
    {
        var r = MageSimRequest.CreatePreset(preset);
        r.BaseSpellHitPercent = 100;
        r.DurationSeconds = 5;
        r.PrePullSpell = spell;
        var run = new MageSimRunner().Run(r).Run;
        var launch=Assert.Single(run.Timeline,e=>e.TimeSeconds==0 && e.AbilityKey==spell &&
            e.Type==CombatEventType.AbilityCastCompleted);
        var hit=Assert.Single(run.Timeline,e=>e.AbilityExecutionId==launch.AbilityExecutionId &&
            e.Type==CombatEventType.Damage && !e.IsPeriodic);
        Assert.Equal(spell switch {
            "fireball" or "frostfire-bolt"=>1.097m, "pyroblast"=>1.069m,
            "arcane-wrath"=>1.0995m, "frostbolt"=>.731m, _=>0m },hit.TimeSeconds);
    }

    [Fact]
    public void MissSpendsManaAndSuppressesPeriodicEffects()
    {
        var r = Build();
        r.PrePullSpell = "fireball";
        r.Talents.Ranks.Remove("precision");
        r.BaseSpellHitPercent = 0;
        r.DurationSeconds = 2.1m;
        var run = new MageSimRunner().Run(r).Run;
        var miss = Assert.Single(run.Timeline,e => e.Type == CombatEventType.Damage);
        Assert.Equal(1.097m,miss.TimeSeconds);
        Assert.Equal(0m,miss.Amount);
        Assert.False(miss.IsPeriodic);
        Assert.Equal("miss",miss.ResultKey);
        Assert.Contains(run.Timeline,e => e.TimeSeconds == 0m &&
            e.Type == CombatEventType.ResourceChanged && e.Amount < 0m);
    }

    [Fact]
    public void CannotPrecastWithoutMana()
    {
        var r = Build();
        r.PrePullSpell = "fireball";
        r.StartingManaPercent = 0;
        Assert.Throws<ArgumentException>(() => new MageSimRunner().Run(r));
    }
}
