using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageFireBlastTiming
{
    private static MageSimRequest Fire()
    {
        var r=MageSimRequest.CreatePreset("fire");
        r.BaseSpellHitPercent=100m;
        r.SpellCritPercent=0m;
        r.UseHeatingUp=r.UseCombustion=false;
        r.UseScorch=true;
        r.InputLatencyMs=0m;
        r.DurationSeconds=18m;
        r.Talents.Ranks["improved-scorch"]=3;
        r.Talents.Ranks["improved-fire-blast"]=2;
        return r;
    }

    [Theory]
    [InlineData(0,8)]
    [InlineData(1,7)]
    [InlineData(2,6)]
    public void SharedCategoryAllowsTalentedFireBlastRepeats(int rank,int seconds)
    {
        var r=Fire();
        r.Talents.Ranks["improved-fire-blast"]=rank;
        r.CustomPriority=["fire-blast","scorch"];
        var blasts=new MageSimRunner().Run(r).Run.Timeline
            .Where(e=>e.Type==CombatEventType.AbilityCastStarted && e.AbilityKey=="fire-blast")
            .Select(e=>e.TimeSeconds).ToArray();
        Assert.True(blasts.Length>=2);
        // Scorch occupies whole 1.5-second slots between casts.
        Assert.Equal(Math.Ceiling(seconds/1.5m)*1.5m,blasts[1]-blasts[0]);
    }

    [Fact]
    public void ScorchFillerKeepsArcaneRefreshAndBarrageAfterScorchStacks()
    {
        var r=Fire();
        r.UseScorchFiller=true;
        r.Talents.Ranks["arcane-blast"]=1;
        r.Talents.Ranks["missile-barrage"]=2;
        r.Tuning.MissileBarrageArcaneBlastChancePercent=100m;
        r.Tuning.MissileBarrageOtherChancePercent=0m;
        r.DurationSeconds=35m;
        r.Character.BaseStats.Values["intellect"]=2000m;
        var casts=new MageSimRunner().Run(r).Run.Timeline
            .Where(e=>e.Type==CombatEventType.AbilityCastStarted).Select(e=>e.AbilityKey).ToList();
        Assert.DoesNotContain("fireball",casts);
        Assert.Equal(5,casts.TakeWhile(k=>k!="arcane-blast").Count(k=>k=="scorch"));
        Assert.Contains("arcane-blast",casts);
        Assert.Contains("arcane-missiles",casts);
        Assert.Contains("scorch",casts.SkipWhile(k=>k!="arcane-missiles"));
    }

    [Fact]
    public void ScorchFillerRespectsOtherRotationChoices()
    {
        var r=Fire();
        r.UseScorchFiller=true;
        string Filler()=>MageAdaptiveRotation.Build(r).Entries[^1].AbilityKey;
        Assert.Equal("scorch",Filler());
        r.UseFrostfireBolt=true;
        Assert.Equal("frostfire-bolt",Filler());
        r.UseFrostfireBolt=false;
        r.UseScorch=false;
        Assert.Equal("fireball",Filler());
        r.UseScorch=true;
        r.RotationPolicy="legacy";
        Assert.Equal("fireball",Filler());
        r.RotationPolicy="adaptive";
        r.CustomPriority=["fireball"];
        Assert.Equal("fireball",Filler());
    }

    [Fact]
    public void AdaptiveFireBridgesLastSlotAfterFiveScorchesAndKeepsFireball()
    {
        var r=Fire();
        var casts=new MageSimRunner().Run(r).Run.Timeline
            .Where(e=>e.Type==CombatEventType.AbilityCastStarted).ToList();
        Assert.Contains(casts,e=>e.TimeSeconds==6m && e.AbilityKey=="fire-blast");
        Assert.Equal(5,casts.Count(e=>e.TimeSeconds<10.5m && e.AbilityKey=="scorch"));
        Assert.Contains(casts,e=>e.TimeSeconds==10.5m && e.AbilityKey=="scorch");
        Assert.Contains(casts,e=>e.TimeSeconds==12m && e.AbilityKey=="fire-blast");
        Assert.Contains(casts,e=>e.TimeSeconds==13.5m && e.AbilityKey=="fireball");

        r.CustomPriority=["fire-blast","fireball"];
        Assert.DoesNotContain(new MageSimRunner().Run(r).Run.Timeline,e=>e.AbilityKey=="scorch");
    }
}
