using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class MageRaidLogTests
{
    [Theory]
    [InlineData(10,260,397.6)]
    [InlineData(11,290,475)]
    public void FrostboltUsesSelectedRankWithoutChangingSavedTuning(int rank,int mana,double damage)
    {
        var r=MageSimRequest.CreatePreset("frost");
        r.Talents=new();
        r.FrostboltRank=rank;
        r.CustomPriority=["frostbolt"];
        r.SpellCritPercent=0;
        r.BaseSpellHitPercent=100;
        r.DurationSeconds=3.1m;
        r.ProjectileMode="instant";
        var run=new MageSimRunner().Run(r);
        var hit=Assert.Single(run.Run.Timeline,e=>e.Type==CombatEventType.Damage &&
            e.AbilityKey=="frostbolt");
        Assert.Equal((decimal)damage+.814m*run.SpellPower,hit.Amount);
        Assert.Contains(run.Run.Timeline,e=>e.Type==CombatEventType.ResourceChanged &&
            e.AbilityKey=="frostbolt" && e.Amount==-mana);
        Assert.Equal(290m,r.Tuning.FrostboltMana);
        Assert.Equal(475m,r.Tuning.FrostboltDamage);
        r.FrostboltRank=9;
        Assert.Throws<ArgumentException>(()=>new MageSimRunner().Run(r));
    }

    [Fact]
    public void FrostHybridRefreshesBlastBetweenFillersOnlyWhenAdaptive()
    {
        var r=MageSimRequest.CreatePreset("frost");
        r.Talents=new() { ArcanePointsSpent=17,FrostPointsSpent=34,
            Ranks=new() { ["arcane-blast"]=1,["improved-frostbolt"]=5 } };
        r.DurationSeconds=42;
        r.UseEvocation=false;
        r.BaseSpellHitPercent=100;
        var runner=new MageSimRunner();
        var run=runner.Run(r);
        Assert.InRange(run.ArcaneBlastCasts,2,3);
        Assert.True(run.DamageByAbility["frostbolt"]>run.DamageByAbility["arcane-blast"]);
        r.CustomPriority=["frostbolt"];
        Assert.Equal(0,runner.Run(r).ArcaneBlastCasts);
        r.CustomPriority=[];
        r.RotationPolicy="legacy";
        Assert.Equal(0,runner.Run(r).ArcaneBlastCasts);
    }
}
