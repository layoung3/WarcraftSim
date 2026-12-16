using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class MageProjectileTests
{
    private static MageSimRequest Setup(string spell="frostbolt", string spec="frost")
    {
        var r=MageSimRequest.CreatePreset(spec);
        r.DurationSeconds=12;
        r.UseEvocation=false;
        r.UseMissileBarrage=false;
        r.BaseSpellHitPercent=100;
        r.SpellCritPercent=0;
        r.CustomPriority=[spell];
        return r;
    }

    [Theory]
    [InlineData("Bandalar",337)]
    [InlineData("Elder Tangleclaw",486.5)]
    [InlineData("Elder Minderel",746)]
    [InlineData("Onyxia",1076)]
    [InlineData("Unknown",731)]
    public void LoggedFrostboltDelaysDoNotDelayTheNextCast(string encounter,double milliseconds)
    {
        var r=Setup();
        r.SoloEncounter=new(){Enabled=true,Profile=encounter};
        var events=new MageSimRunner().Run(r).Run.Timeline.Where(e=>e.AbilityKey=="frostbolt").ToArray();
        var first=events.First(e=>e.Type==CombatEventType.AbilityCastCompleted);
        var hit=events.First(e=>e.Type==CombatEventType.Damage);
        Assert.Equal(first.AbilityExecutionId,hit.AbilityExecutionId);
        Assert.Equal((decimal)milliseconds/1000m,hit.TimeSeconds-first.TimeSeconds);
        Assert.Contains(events,e=>e.Type==CombatEventType.AbilityCastStarted &&
            e.AbilityExecutionId!=first.AbilityExecutionId && e.TimeSeconds<hit.TimeSeconds);
        Assert.Contains(events,e=>e.Type==CombatEventType.AuraApplied && e.TimeSeconds==hit.TimeSeconds);
    }

    [Theory]
    [InlineData("fireball","fire",24)]
    [InlineData("pyroblast","fire",24)]
    [InlineData("arcane-wrath","arcane",24)]
    [InlineData("frostfire-bolt","frost",24)]
    [InlineData("ice-lance","frost",38)]
    [InlineData("frostbolt","frost",28)]
    [InlineData("scorch","fire",0)]
    public void DistanceUsesTheClientSpeed(string spell,string spec,int speed)
    {
        var r=Setup(spell,spec);
        r.ProjectileMode="distance";
        r.ProjectileDistanceYards=19m;
        var events=new MageSimRunner().Run(r).Run.Timeline.Where(e=>e.AbilityKey==spell).ToList();
        var first=events.First(e=>e.Type==CombatEventType.AbilityCastCompleted);
        var hit=events.First(e=>e.Type==CombatEventType.Damage);
        Assert.Equal(first.TimeSeconds+(speed==0?0:19m/speed),hit.TimeSeconds);
    }

    [Fact]
    public void PrecastSpendsAtPullButDamageCanFallOutsideTheFight()
    {
        var r=Setup("fireball","fire");
        r.PrePullSpell="fireball";
        r.DurationSeconds=1;
        var flight=new MageSimRunner().Run(r);
        Assert.Equal(0,flight.DamageDone);
        Assert.Contains(flight.Run.Timeline,e=>e.TimeSeconds==0 && e.AbilityKey=="fireball" &&
            e.Type==CombatEventType.ResourceChanged && e.Amount<0);
        r.ProjectileMode="instant";
        Assert.True(new MageSimRunner().Run(r).DamageDone>0);
    }

    [Fact]
    public void MissileTicksCanArriveAfterChannelCompletion()
    {
        var r=Setup("arcane-missiles","arcane");
        r.ProjectileMode="distance";
        r.ProjectileDistanceYards=30m;
        r.DurationSeconds=7;
        var events=new MageSimRunner().Run(r).Run.Timeline;
        var start=events.First(e=>e.Type==CombatEventType.AbilityChannelStarted);
        var end=events.First(e=>e.Type==CombatEventType.AbilityChannelCompleted);
        var missiles=events.Where(e=>e.Type==CombatEventType.Damage && e.IsChannelTick &&
            e.AbilityExecutionId==start.AbilityExecutionId).ToArray();
        Assert.Equal(5,missiles.Length);
        Assert.Equal(start.TimeSeconds+2.5m,missiles[0].TimeSeconds);
        Assert.Equal(end.TimeSeconds+1.5m,missiles[^1].TimeSeconds);
    }

    [Fact]
    public void HeroCharmCannotLosePowerFromAnAlreadyLaunchedFireball()
    {
        var r=Setup("fireball","arcane");
        r.Character.Equipment.Items=[new(){ItemId=19950,SlotKey="trinket1"}];
        r.Talents.Ranks["arcane-instability"]=0;
        r.ProjectileMode="distance";
        r.ProjectileDistanceYards=36;
        var result=new MageSimRunner().Run(r);
        var hits=result.Run.Timeline.Where(e=>e.Type==CombatEventType.Damage && e.AbilityKey=="fireball").ToList();
        var first=hits.First();
        Assert.Equal((r.Tuning.FireballDamage+result.SpellPower+204m)*(first.IsCritical?1.5m:1m),first.Amount);
        Assert.Equal(first.TimeSeconds+2m,hits.First(e=>e.IsPeriodic).TimeSeconds);
    }

    [Fact]
    public void RejectInvalidTiming()
    {
        var r=Setup();
        r.ProjectileMode="distance";
        r.ProjectileDistanceYards=-1;
        Assert.Throws<ArgumentException>(()=>new MageSimRunner().Run(r));
        r.ProjectileMode="unknown";
        Assert.Throws<ArgumentException>(()=>new MageSimRunner().Run(r));
    }
}
