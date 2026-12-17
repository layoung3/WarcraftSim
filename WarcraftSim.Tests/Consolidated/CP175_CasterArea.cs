using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class Cp175CasterAreaTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void OneChainRollPerCastAndIndependentOverloadFalloff(int targets)
    {
        var request = new ElementalShamanSimRequest {
            DurationSeconds=12m, TargetCount=targets, BaseSpellHitPercent=100m,
            SpellCritPercent=0m, CustomPriority=["chain-lightning"],
            UseLightningOverload=true
        };
        request.Character=new() {ClassKey="shaman",SpecializationKey="elemental",Level=60,RulesetKey="wow-forever"};
        request.Character.BaseStats.Set("intellect",200m);
        request.Talents.Ranks.Remove("thundering-strikes");
        request.Talents.Ranks.Remove("concussion");
        request.Character.BaseStats.Set("spell-power",100m);
        request.Tuning.ChainLightningDamage=100m;
        request.Tuning.LightningOverloadChancePercentRank3=100m;
        var result=new ElementalShamanSimRunner().Run(request);
        Assert.Equal(2,result.LightningOverloadProcs);
        foreach(var key in new[]{"chain-lightning","lightning-overload-chain"})
        {
            var hits=result.Run.Timeline.Where(e=>e.Type==CombatEventType.Damage && e.AbilityKey==key);
            decimal[] expected=[157.1m,109.97m,76.979m];
            var perCast=expected.Take(targets).Select(x=>key=="chain-lightning"?x:x/2m);
            Assert.Equal(perCast.Concat(perCast),hits.Select(e=>e.Amount!.Value));
        }
    }

    [Fact]
    public void HurricaneSpendsOnceAndHitsEachEligibleTargetTenTimes()
    {
        var request=new BalanceDruidSimRequest {
            DurationSeconds=10.1m, AdditionalTargets=3, HurricaneSecondaryTargetLimit=2,
            BaseSpellHitPercent=100m, SpellCritPercent=0m, CustomPriority=["hurricane"],
            UseOmenOfClarity=false, Talents=new(){Ranks=[]}
        };
        request.Character.BaseStats.Set("spell-power",100m);
        request.Character.BaseStats.Set("intellect",61.6m);
        var result=new BalanceDruidSimRunner().Run(request);
        var events=result.Run.Timeline;
        var debit=Assert.Single(events,e=>e.Type==CombatEventType.ResourceChanged && e.Amount<0);
        Assert.Equal(0m,debit.TimeSeconds);
        Assert.Equal(-1495m,debit.Amount);
        var hits=events.Where(e=>e.Type==CombatEventType.Damage).ToArray();
        Assert.Equal(30,hits.Length);
        Assert.All(hits,e=>Assert.Equal(135m,e.Amount));
        foreach(var key in new[]{"target","target-1","target-2"})
            Assert.Equal(Enumerable.Range(1,10).Select(x=>(decimal)x),hits.Where(e=>e.TargetActorKey==key).Select(e=>e.TimeSeconds));
        Assert.Equal(4050m,result.DamageDone);
    }
}

public sealed partial class CP175_ShamanClassWideMechanics
{
    [Fact]
    public void ClassWideOverloadUsesEachJumpOnceAndGeneratesNoThreat()
    {
        var ranks=Elemental();
        ranks["lightning-overload"]=3;
        var request=Request(ranks);
        request.DurationSeconds=240m;
        request.TargetDistanceYards=30m;
        request.ClassWideTargetCount=3;
        request.CustomPriority=["chain-lightning"];
        var result=Run(request);
        var hits=Events(result,CombatEventType.Damage,"lightning-overload-chain");
        Assert.NotEmpty(hits);
        Assert.Equal(3m*result.Run.CustomMetrics["shaman-lightning-overload-procs"],hits.Length);
        foreach(var group in hits.Chunk(3))
        {
            Assert.Equal(new[]{"target","target-2","target-3"},group.Select(e=>e.TargetActorKey));
            decimal[] factors=[1m,.7m,.49m];
            for(var i=0;i<3;i++)
                Assert.Equal(567.1m*1.05m*.5m*factors[i]*(group[i].IsCritical?1.5m:1m),group[i].Amount);
        }
        Assert.Empty(Events(result,CombatEventType.ThreatChanged,"lightning-overload-chain"));
        Assert.Empty(Events(result,CombatEventType.ResourceChanged,"lightning-overload-chain"));
    }
}
