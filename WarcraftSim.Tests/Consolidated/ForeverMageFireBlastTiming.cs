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
