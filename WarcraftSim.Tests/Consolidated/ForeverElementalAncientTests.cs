using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverElementalAncientTests
{
    [Fact]
    public void MasteryHasNoGcdAndReturnsAfterTwoMinutes()
    {
        var request = new ElementalShamanSimRequest {
            CustomPriority=["elemental-mastery","lightning-bolt"], DurationSeconds=130,
            TargetMaximumHealth=1000000, Tuning=new(){ LightningBoltMana=0 }
        };
        var sim = new ElementalShamanSimRunner().Run(request);
        var starts = sim.Run.Timeline.Where(e=>e.Type==CombatEventType.AbilityCastStarted).ToList();
        Assert.Equal(2,sim.ElementalMasteryCasts);
        Assert.InRange(starts.First(e=>e.AbilityKey=="lightning-bolt").TimeSeconds,0m,.001m);
        Assert.InRange(starts.Last(e=>e.AbilityKey=="elemental-mastery").TimeSeconds,120m,122.01m);
    }

    [Fact]
    public void AdaptiveSingleTargetChainsUseSurplusManaOutsideMastery()
    {
        var request = new ElementalShamanSimRequest {
            DurationSeconds=35, UseLavaBurst=false, UseManaSpringTotem=false,
            UseFlameShock=false, UseSearingTotem=false, TargetMaximumHealth=1000000
        };
        request.Character.BaseStats.Set("intellect",1000);
        var runner = new ElementalShamanSimRunner();
        var sim = runner.Run(request);
        var casts = sim.Run.Timeline.Where(e=>e.AbilityKey=="chain-lightning" &&
            e.Type==CombatEventType.AbilityCastStarted).ToList();
        Assert.NotEmpty(casts);
        Assert.All(casts,e=>Assert.True(e.TimeSeconds>=15));
        request.UseChainLightning=false;
        Assert.DoesNotContain(runner.Run(request).Run.Timeline,e=>e.AbilityKey=="chain-lightning");
    }

    [Fact]
    public void DownrankedBoltUsesItsOwnHalfDamageOverload()
    {
        var request = new ElementalShamanSimRequest {
            DurationSeconds=12, CustomPriority=["lightning-bolt-rank7"], AllowDownranking=true,
            BaseSpellHitPercent=100, SpellCritPercent=0, Tuning=new(){LightningOverloadChancePercentRank3=100}
        };
        var sim = new ElementalShamanSimRunner().Run(request);
        var hits = sim.Run.Timeline.Where(e=>e.Type==CombatEventType.Damage &&
            e.AbilityKey=="lightning-overload-bolt-rank7").ToList();
        Assert.NotEmpty(hits);
        Assert.Equal(sim.LightningOverloadProcs,hits.Count);
        Assert.All(hits,e=>Assert.Equal((199m+33m+sim.SpellPower*.714m*.75m)*1.05m*.5m*(e.IsCritical?2m:1m),e.Amount));
    }
}
