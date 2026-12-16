using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using Xunit;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageRevelationTests
{
    private static MageSimRequest Setup(string spell)
    {
        var r=MageSimRequest.CreatePreset("arcane");
        r.CustomPriority=[spell];
        r.DurationSeconds=240;
        r.TargetMaximumHealth=10000000;
        r.Character.BaseStats.Set("mana",100000m);
        r.BaseSpellHitPercent=100;
        r.SpellCritPercent=0;
        r.UseEvocation=false;
        r.CaptureTimeline=true;
        r.Seed=132001;
        r.Character.Equipment.Items.Add(new() { ItemId=22383, SlotKey="main-hand", EnchantSpellId=1248805 });
        return r;
    }

    [Theory]
    [InlineData("fireball")]
    [InlineData("arcane-missiles")]
    [InlineData("arcane-explosion")]
    [InlineData("blizzard")]
    public void ChargesApplyOnlyToOneLaunchIncludingAllItsTargets(string spell)
    {
        var r=Setup(spell);
        r.AdditionalTargets=2;
        r.ProjectileMode="instant";
        var run=new MageSimRunner().Run(r).Run;
        var hits=run.Timeline.Where(e=>e.Type==CombatEventType.Damage && e.AbilityKey==spell &&
            e.Amount>0 && !e.IsPeriodic).GroupBy(e=>(e.AbilityExecutionId,e.TimeSeconds)).ToArray();
        var rolls=run.CustomMetrics["mage-revelation-rolls"];
        var spent=run.CustomMetrics["mage-revelation-spent"];
        Assert.True(spent>0);
        Assert.Equal(hits.Count(g=>!g.First().IsCritical),rolls);
        Assert.True(hits.Count(g=>g.All(e=>e.IsCritical))>=spent);
        Assert.True(rolls>spent);
        Assert.InRange(run.CustomMetrics["mage-revelation-procs"]-spent,0m,1m);
    }

    [Fact]
    public void FullyCriticalHitsAndUnequippedEnchantDoNotRoll()
    {
        var r=Setup("fireball");
        r.SpellCritPercent=100;
        Assert.Equal(0,new MageSimRunner().Run(r).Run.CustomMetrics["mage-revelation-rolls"]);
        r.SpellCritPercent=0;
        r.Character.Equipment.Items.Single().EnchantSpellId=null;
        Assert.Equal(0,new MageSimRunner().Run(r).Run.CustomMetrics["mage-revelation-rolls"]);
    }
}
