using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageArcaneFireTests
{
    // WoWSims Arcane Fire 050205203100311531-525000012001-003
    private static MageSimRequest Hybrid()
    {
        var r=MageSimRequest.CreatePreset("arcane");
        r.Talents=new() { ArcanePointsSpent=32,FirePointsSpent=16,FrostPointsSpent=3,
            Ranks=new() {
                ["improved-channeling"]=5,["arcane-subtlety"]=2,["arcane-concentration"]=5,
                ["missile-barrage"]=2,["arcane-impact"]=3,["arcane-blast"]=1,
                ["arcane-meditation"]=3,["arcane-wrath"]=1,["presence-of-mind"]=1,
                ["arcane-mind"]=5,["arcane-instability"]=3,["arcane-power"]=1,
                ["incineration"]=5,["accelerant"]=2,["ignite"]=5,["pyroblast"]=1,
                ["improved-fire-blast"]=2,["heating-up"]=1,["precision"]=3
            }};
        r.DurationSeconds=90m;
        r.ProjectileMode="instant";
        r.InputLatencyMs=0;
        r.BaseSpellHitPercent=r.SpellCritPercent=100m;
        r.Character.BaseStats.Values["intellect"]=2000m;
        r.TargetMaximumHealth=10_000_000m;
        r.UseEvocation=r.UseMissileBarrage=false;
        r.UsePresenceOfMind=true;
        return r;
    }

    private static CombatEvent[] Starts(MageSimRequest request) =>
        new MageSimRunner().Run(request).Run.Timeline
            .Where(e=>e.Type==CombatEventType.AbilityCastStarted).ToArray();

    [Fact]
    public void FireBlastBuildsHeatAndPresenceIsReservedForWrath()
    {
        var casts=Starts(Hybrid());
        Assert.Equal(new[]{"fire-blast","presence-of-mind","arcane-wrath"},
            casts.Take(3).Select(e=>e.AbilityKey));
        var secondBlast=Array.FindIndex(casts,1,e=>e.AbilityKey=="fire-blast");
        Assert.True(secondBlast>0);
        Assert.Equal("pyroblast",casts[secondBlast+1].AbilityKey);
        Assert.Contains(casts,e=>e.AbilityKey=="scorch");
        Assert.DoesNotContain(casts,e=>e.AbilityKey=="fireball");
    }

    [Fact]
    public void ReadyWrathDoesNotWaitForFourBlastStacks()
    {
        var r=Hybrid();
        r.UsePresenceOfMind=false;
        var casts=Starts(r);
        var wrath=Array.FindIndex(casts,e=>e.AbilityKey=="arcane-wrath");
        var blast=Array.FindIndex(casts,e=>e.AbilityKey=="arcane-blast");
        Assert.True(wrath>=0 && blast>wrath);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WrathCooldownRunsFromCompletionEvenAfterPresence(bool instant)
    {
        var r=Hybrid();
        r.DurationSeconds=25;
        r.CustomPriority=instant?["presence-of-mind","arcane-wrath"]:["arcane-wrath"];
        var timeline=new MageSimRunner().Run(r).Run.Timeline.Where(e=>e.AbilityKey=="arcane-wrath").ToList();
        var starts=timeline.Where(e=>e.Type==CombatEventType.AbilityCastStarted).ToArray();
        var ends=timeline.Where(e=>e.Type==CombatEventType.AbilityCastCompleted).ToArray();
        Assert.True(starts.Length>=3);
        Assert.Equal(instant?0m:3.3m,ends[0].TimeSeconds-starts[0].TimeSeconds);
        for(var i=1;i<starts.Length;i++)
            Assert.InRange(starts[i].TimeSeconds-ends[i-1].TimeSeconds,6m,6.01m);
    }

    [Fact]
    public void TwoHeatAtTheEndDoesNotTriggerTheDeepFireFinisher()
    {
        var r=Hybrid();
        r.DurationSeconds=5m;
        var result=new MageSimRunner().Run(r);
        Assert.Equal(2m,result.Run.CustomMetrics["mage-heating-up-charges-at-end"]);
        Assert.Equal(0,result.HeatingUpPyroblasts);
    }

    [Fact]
    public void SurplusManaAllowsExtraBlastsAfterFourStacks()
    {
        var r=Hybrid();
        r.DurationSeconds=35m;
        var casts=Starts(r);
        Assert.DoesNotContain(casts,e=>e.AbilityKey=="scorch");
        // The fixed stack lifetime starts when the first Blast completes.
        var blasts=casts.Where(e=>e.AbilityKey=="arcane-blast").ToArray();
        Assert.True(blasts.Count(e=>e.TimeSeconds<blasts[0].TimeSeconds+18m)>4);
    }

    [Fact]
    public void ExplicitPriorityAndDisabledHeatingUpBypassTheHybridPolicy()
    {
        var r=Hybrid();
        r.CustomPriority=["fireball"];
        var casts=Starts(r);
        Assert.NotEmpty(casts);
        Assert.All(casts,e=>Assert.Equal("fireball",e.AbilityKey));
        r.CustomPriority=[];
        r.UseHeatingUp=false;
        Assert.DoesNotContain(MageAdaptiveRotation.Build(r).Entries,e=>e.AbilityKey is "pyroblast" or "scorch");
    }

    [Fact]
    public void HybridBuildsChargesBeforePairingPowerWithOrcRacial()
    {
        var r=Hybrid();
        r.Character.Race="orc";
        r.UseRacialActive=r.UseArcanePower=true;
        r.SpellCritPercent=0;
        r.PrePullSpell=null;
        var events=new MageSimRunner().Run(r).Run.Timeline;
        var first=events.First(e=>e.Type==CombatEventType.AbilityCastStarted);
        Assert.Equal("arcane-wrath",first.AbilityKey);
        var power=events.First(e=>e.AbilityKey=="arcane-power" && e.Type==CombatEventType.AuraApplied);
        var racial=events.First(e=>e.AbilityKey=="cp173-orc-blood-fury" && e.Type==CombatEventType.AuraApplied);
        Assert.Equal(power.TimeSeconds,racial.TimeSeconds);
        Assert.Equal(3,events.Count(e=>e.AbilityKey=="arcane-blast" &&
            e.Type==CombatEventType.AbilityCastCompleted && e.TimeSeconds<=power.TimeSeconds));
    }

    [Fact]
    public void ShortPullDoesNotWaitForBlastCharges()
    {
        var r=Hybrid();
        r.DurationSeconds=10;
        r.UseArcanePower=true;
        Assert.Contains(Starts(r),e=>e.AbilityKey=="arcane-power" && e.TimeSeconds<3);
    }
}
