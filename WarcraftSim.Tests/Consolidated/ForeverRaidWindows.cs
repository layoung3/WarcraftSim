using WarcraftSim.Api.Simulation;
using Xunit;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverRaidWindows
{
    [Theory]
    [InlineData(1272794, "frost", 1)]
    [InlineData(1287664, "arcane", 120)]
    [InlineData(1293889, "fire", 125)]
    [InlineData(1293889, "frost", 100)]
    [InlineData(1294510, "fire", 0)]
    public void WindowsAreHalfOpenAndSchoolSpecific(int id,string school,int percent)
    {
        var window = new BossDamageWindow { SpellId=id, Start=10, End=20 };
        Assert.Equal(1m,window.Multiplier(9.99m,school));
        Assert.Equal(percent/100m,window.Multiplier(10m,school));
        Assert.Equal(1m,window.Multiplier(20m,school));
    }

    [Fact]
    public void MageDamageChangesAndOverlapsAreRejected()
    {
        var request = MageSimRequest.CreatePreset("frost");
        request.DurationSeconds=30;
        request.SoloEncounter.Enabled=true;
        var runner = new MageSimRunner();
        var baseline=runner.Run(request).DamageDone;
        Assert.True(baseline>0);
        var window = new BossDamageWindow { SpellId=1287664, Start=0, End=30 };
        request.SoloEncounter.DamageWindows.Add(window);
        Assert.InRange(runner.Run(request).DamageDone/baseline,1.19m,1.21m);
        request.SoloEncounter.DamageWindows.Add(window);
        Assert.Throws<ArgumentException>(()=>runner.Run(request));
    }

    [Fact]
    public void GharalisTransitionSuppressesOnlyTheImpactInsideTheSwap()
    {
        var request = MageSimRequest.CreatePreset("fire");
        request.CustomPriority=["fireball"];
        request.PrePullSpell="fireball";
        request.DurationSeconds=9;
        request.ProjectileMode="distance";
        request.ProjectileDistanceYards=24m;
        request.BaseSpellHitPercent=100;
        request.SoloEncounter.Enabled=true;
        request.SoloEncounter.DamageWindows=[
            new() { SpellId=1287664, IsTransition=true, Start=1, End=1.35m },
            new() { SpellId=1287664, Start=1.35m, End=7 }
        ];
        var events = new MageSimRunner().Run(request).Run.Timeline;
        Assert.DoesNotContain(events,e=>e.Type==CombatEventType.Damage &&
            e.TimeSeconds>=1 && e.TimeSeconds<1.35m && e.Amount>0m);
        Assert.Contains(events,e=>e.AbilityKey=="fireball" && e.Type==CombatEventType.Damage &&
            e.TimeSeconds>1.35m && e.Amount>0m);
        request.SoloEncounter.DamageWindows[0].SpellId=1293889;
        Assert.Throws<ArgumentException>(()=>new MageSimRunner().Run(request));
    }

    [Fact]
    public void SuccessiveWavesDoNotShareTargetsOrExpandSpellHitCaps()
    {
        var request=MageSimRequest.CreatePreset("arcane");
        request.CustomPriority=["arcane-explosion"];
        request.BaseSpellHitPercent=100;
        request.Character.BaseStats.Values["mana"]=20000;
        request.DurationSeconds=18;
        request.AdditionalTargets=24;
        var runner=new MageSimRunner();
        Assert.Throws<ArgumentException>(()=>runner.Run(request));
        request.SoloEncounter.Enabled=true;
        for (var i=1;i<=24;i++)
        {
            var start=i<=6 ? 0m : i<=14 ? 6m : 12m;
            request.SoloEncounter.AddWindows.Add(new() {
                TargetKey=$"target-{i}", SpawnTimeSeconds=start, DespawnTimeSeconds=start+5m });
        }
        var hits=runner.Run(request).Run.Timeline.Where(e=>e.Type==CombatEventType.Damage &&
            e.AbilityKey=="arcane-explosion").ToArray();
        Assert.All(hits.GroupBy(e=>e.AbilityExecutionId),g=>Assert.InRange(g.Count(),1,9));
        foreach(var add in request.SoloEncounter.AddWindows)
            Assert.All(hits.Where(e=>e.TargetActorKey==add.TargetKey),
                e=>Assert.True(e.TimeSeconds>=add.SpawnTimeSeconds && e.TimeSeconds<add.DespawnTimeSeconds));
        Assert.Contains(hits,e=>e.TargetActorKey=="target-15" && e.Amount>0);
    }

    [Theory]
    [InlineData("fire","arcane-explosion")]
    [InlineData("frost","arcane-explosion")]
    [InlineData("arcane","flamestrike")]
    public void TrainedAreaSpellsCanBeEnabledAcrossSpecs(string spec,string spell)
    {
        var request=MageSimRequest.CreatePreset(spec);
        request.RotationPolicy="adaptive";
        request.DurationSeconds=20;
        request.SoloEncounter.Enabled=true;
        request.AdditionalTargets=1;
        request.UseArcaneExplosion=spell=="arcane-explosion";
        request.UseFlamestrike=spell=="flamestrike";
        request.SoloEncounter.AddWindows.Add(new() {
            TargetKey="target-1", SpawnTimeSeconds=3, DespawnTimeSeconds=16 });
        var casts=new MageSimRunner().Run(request).Run.Timeline.Where(e=>
            e.Type==CombatEventType.AbilityCastStarted && e.AbilityKey==spell).ToArray();
        Assert.NotEmpty(casts);
        Assert.All(casts,e=>Assert.True(e.TimeSeconds>=3 && e.TimeSeconds<16));
    }
}
