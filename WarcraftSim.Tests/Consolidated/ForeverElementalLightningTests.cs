using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Shaman;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverElementalLightningTests
{
    private static ElementalShamanSimRequest Chain() => new()
    {
        TargetCount=3, BaseSpellHitPercent=100, SpellCritPercent=0,
        CustomPriority=["chain-lightning"], DurationSeconds=40,
        Talents=new() { ElementalPointsSpent=31, EnhancementPointsSpent=0, RestorationPointsSpent=0,
            Ranks=new(){["elemental-alacrity"]=3,["lightning-overload"]=3}},
        Tuning=new(){LightningOverloadChancePercentRank3=100,ChainLightningMana=0}
    };

    [Fact]
    public void ChainAndOverloadFallOffFromTheirOwnPrimaryTargets()
    {
        var result = new ElementalShamanSimRunner().Run(Chain());
        var damage = result.Run.Timeline.Where(e=>e.Type==CombatEventType.Damage).ToList();
        var copies = damage.Where(e=>e.AbilityKey=="lightning-overload-chain")
            .GroupBy(e=>e.AbilityExecutionId).ToList();
        Assert.Equal(result.LightningOverloadProcs,copies.Count);
        Assert.Contains(copies,g=>g.First().TargetActorKey!="target");
        foreach(var group in damage.GroupBy(e=>e.AbilityExecutionId))
        {
            Assert.Equal(3,group.Select(e=>e.TargetActorKey).Distinct().Count());
            var expected=(523.2m+33m+.714m*result.SpellPower)*
                (group.First().AbilityKey=="chain-lightning"?1m:.5m);
            foreach(var hit in group)
            {
                Assert.Equal(expected*(hit.IsCritical?1.5m:1m),hit.Amount);
                expected*=.7m;
            }
        }
    }

    [Fact]
    public void FocusRollsOncePerCastEvenWhenEveryTargetMisses()
    {
        var r=Chain();
        r.BaseSpellHitPercent=0;
        r.Character.Equipment.Items.Clear();
        r.Character.Buffs.Selections.Clear();
        r.Character.BaseStats.Values=new(){["intellect"]=1000m};
        r.Talents.Ranks["elemental-focus"]=1;
        r.DurationSeconds=450;
        var runner=new ElementalShamanSimRunner();
        var three=runner.Run(r);
        Assert.Equal(0,three.LightningOverloadProcs);
        Assert.True(three.ClearcastingProcs>0);
        var casts=three.Run.Timeline.Count(e=>e.Type==CombatEventType.AbilityCastCompleted
            && e.AbilityKey=="chain-lightning");
        Assert.Equal(casts,three.Run.CustomMetrics["shaman-focus-rolls"]);
    }

    [Fact]
    public void Level60ClientDefaultsUseUpdatedLightningAndShockRanks()
    {
        var t=new ForeverElementalShamanTuning();
        Assert.Equal(361.4m,t.LightningBoltDamage);
        Assert.Equal(199m,t.Rank7LightningBoltDamage);
        Assert.Equal(531m,t.EarthShockDamage);
        Assert.Equal((10m,20m,30m),(t.LightningOverloadChancePercentRank1,
            t.LightningOverloadChancePercentRank2,t.LightningOverloadChancePercentRank3));
    }
}
