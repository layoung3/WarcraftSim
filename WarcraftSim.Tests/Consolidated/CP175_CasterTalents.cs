using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Druid;

namespace WarcraftSim.Tests.Consolidated;

public sealed class Cp175CasterTalentTests
{
    [Theory]
    [InlineData(1,3330)]
    [InlineData(2,3170)]
    [InlineData(3,3000)]
    public void EclipseUsesRankTableAfterWrath(int rank,int milliseconds)
    {
        var request=new BalanceDruidSimRequest {
            UseMoonfire=false,UseInsectSwarm=false,UseOmenOfClarity=false,
            BaseSpellHitPercent=100m,DurationSeconds=12m
        };
        request.Talents.Ranks["eclipse"]=rank;
        var events=new BalanceDruidSimRunner().Run(request).Run.Timeline;
        var start=events.First(e=>e.Type==CombatEventType.AbilityCastStarted && e.AbilityKey=="starfire");
        var end=events.First(e=>e.Type==CombatEventType.AbilityCastCompleted && e.AbilityKey=="starfire");
        Assert.Equal(milliseconds/1000m,end.TimeSeconds-start.TimeSeconds);
        request.Tuning.EclipseCastReductionPerRank=.1m;
        Assert.Equal(rank*.1m,request.Tuning.EclipseReduction(rank));
    }

    [Theory]
    [InlineData(0,0)]
    [InlineData(1,17)]
    [InlineData(2,33)]
    [InlineData(3,50)]
    public void ReflectionRetainsExactSpiritFractionDuringHurricane(int rank,int percent)
    {
        var request=new BalanceDruidSimRequest {
            CustomPriority=["hurricane"],DurationSeconds=4m,
            Talents=new(){Ranks=new(){["reflection"]=rank}},
            Tuning=new(){ManaRegenPerSecond=100m},
            MajorManaPotionCharges=0
        };
        request.Character.BaseStats.Set("mp5",0m);
        var result=new BalanceDruidSimRunner().Run(request);
        Assert.Equal(result.MaximumMana-1495m+4m*percent,result.EndingMana);
    }

    [Fact]
    public void GenesisIncreasesHurricaneTicksOnlyOnce()
    {
        var spells=ForeverBalanceDruidSpellbook.Create(new(){Ranks=new(){["genesis"]=5}},new(),100m);
        Assert.Equal(141.75m,spells.Single(a=>a.Key=="hurricane").Effects.Single().MinimumValue);
    }

    [Fact]
    public void MissedCastsCanGrantAndConsumeFocusButCannotOverload()
    {
        var request=new ElementalShamanSimRequest {
            DurationSeconds=120m,BaseSpellHitPercent=0m,TargetCount=3,
            CustomPriority=["chain-lightning","lightning-bolt"],
            Character=new(){ClassKey="shaman",SpecializationKey="elemental",Level=60,RulesetKey="wow-forever"}
        };
        request.Character.BaseStats.Set("intellect",2000m);
        request.Talents.Ranks.Remove("tidal-focus");
        request.Tuning.LightningOverloadChancePercentRank3=100m;
        var result=new ElementalShamanSimRunner().Run(request);
        Assert.Equal(0m,result.DamageDone);
        Assert.Equal(0,result.LightningOverloadProcs);
        Assert.True(result.ClearcastingProcs>0);
        Assert.True(result.ClearcastingConsumed>0);
        var spells=result.Run.Timeline.Where(e=>e.Type==CombatEventType.AbilityCastCompleted).ToArray();
        var paid=result.Run.Timeline.Count(e=>e.Type==CombatEventType.ResourceChanged && e.Amount<0);
        Assert.Equal(spells.Length-paid,result.ClearcastingConsumed);
    }
}
