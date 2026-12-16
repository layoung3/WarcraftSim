using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageWisdomTests
{
    private const string Wisdom="judgement-of-wisdom";

    private static MageSimRequest Setup(string spec,string spell)
    {
        var r=MageSimRequest.CreatePreset(spec);
        r.InputLatencyMs=0;
        r.DurationSeconds=90m;
        r.Character.BaseStats.Set("intellect",3000m);
        r.StartingManaPercent=50m;
        r.BaseSpellHitPercent=100m;
        r.ProjectileMode="instant";
        r.CustomPriority=[spell];
        r.UseEvocation=false;
        r.ExternalModifiers.TargetDebuffs=[Wisdom];
        r.ExternalModifiers.TargetDebuffMode="maintained";
        return r;
    }

    private static CombatEvent[] Gains(MageSimRequest r) =>
        new MageSimRunner().Run(r).Run.Timeline.Where(e=>e.AbilityKey==Wisdom &&
            e.Type==CombatEventType.ResourceChanged && e.ResourceKey=="mana").ToArray();

    [Theory]
    [InlineData("arcane","arcane-missiles")]
    [InlineData("fire","fireball")]
    [InlineData("frost","frostbolt")]
    public void OnlyLandedDirectSpellOrMissileHitsPayDuringTheAura(string spec,string spell)
    {
        var r=Setup(spec,spell);
        var timeline=new MageSimRunner().Run(r).Run.Timeline;
        var gains=timeline.Where(e=>e.AbilityKey==Wisdom && e.Type==CombatEventType.ResourceChanged).ToArray();
        Assert.Contains(gains,e=>e.TimeSeconds>40m);
        Assert.All(gains,e=>{
            Assert.Equal(59m,e.Amount);
            Assert.Contains(timeline,hit=>hit.TimeSeconds==e.TimeSeconds && hit.AbilityKey==spell &&
                hit.Type==CombatEventType.Damage && !hit.IsPeriodic && hit.TargetActorKey=="target");
        });
        r.ExternalModifiers.TargetDebuffMode="initial-only";
        var opening=Gains(r);
        Assert.NotEmpty(opening);
        Assert.All(opening,e=>Assert.True(e.TimeSeconds<40m));
        r.ExternalModifiers.TargetDebuffs.Clear();
        Assert.Empty(Gains(r));
    }

    [Fact]
    public void MissesOtherTargetsAndBlizzardWavesNeverRestoreWisdomMana()
    {
        var r=Setup("fire","scorch");
        r.BaseSpellHitPercent=0;
        Assert.Empty(Gains(r));
        r.BaseSpellHitPercent=100;
        r.AdditionalTargets=1;
        r.PriorityConditions=[new(){AbilityKey="scorch",TargetActorKey="target-1"}];
        Assert.Empty(Gains(r));
        Assert.Empty(Gains(Setup("frost","blizzard")));
    }
}
