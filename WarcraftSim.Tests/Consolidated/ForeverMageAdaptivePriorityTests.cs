using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageAdaptivePriorityTests
{
    private static MageSimRequest Setup(string spec)
    {
        var r=MageSimRequest.CreatePreset(spec);
        r.BaseSpellHitPercent=100m;
        r.SpellCritPercent=0;
        r.DurationSeconds=30m;
        r.Character.BaseStats.Values["intellect"]=1000m;
        r.UseEvocation=false;
        return r;
    }

    private static CombatEvent[] Starts(MageSimRequest r) =>
        new MageSimRunner().Run(r).Run.Timeline
            .Where(e=>e.Type==CombatEventType.AbilityCastStarted).ToArray();

    [Theory]
    [InlineData(1,17)]
    [InlineData(2,33)]
    [InlineData(3,50)]
    public void MeditationRetainsRankSpecificSpiritRegen(int rank,int percent)
    {
        var r=Setup("arcane");
        r.DurationSeconds=2m;
        r.CustomPriority=["fire-blast"];
        r.UseMageArmor=false;
        r.Talents.Ranks["arcane-meditation"]=0;
        var baseline=new MageSimRunner().Run(r).EndingMana;
        r.Talents.Ranks["arcane-meditation"]=rank;
        var actual=new MageSimRunner().Run(r).EndingMana;
        // The preset has 180 Spirit, worth 28.75 mana/s before Meditation.
        Assert.Equal(2m*28.75m*percent/100m,actual-baseline);
    }

    [Fact]
    public void PrecastWrathHoldsPresenceUntilWrathCanConsumeIt()
    {
        var r=Setup("arcane");
        r.PrePullSpell="arcane-wrath";
        r.UsePresenceOfMind=true;
        r.UseMissileBarrage=false;
        var casts=Starts(r);
        var presence=Assert.Single(casts,e=>e.AbilityKey=="presence-of-mind");
        Assert.Contains(casts,e=>e.AbilityKey=="fire-blast" && e.TimeSeconds<presence.TimeSeconds);
        Assert.Equal("arcane-wrath",casts[Array.IndexOf(casts,presence)+1].AbilityKey);
    }

    [Theory]
    [InlineData(true,"scorch")]
    [InlineData(false,"fire-blast")]
    public void FireBuildsStackBeforeCombustion(bool frostfire,string opener)
    {
        var r=Setup("fire");
        r.UseScorch=true;
        r.UseFrostfireBolt=frostfire;
        r.Talents.Ranks["improved-scorch"]=3;
        var casts=Starts(r);
        Assert.Equal(opener,casts[0].AbilityKey);
        var combustion=Assert.Single(casts,e=>e.AbilityKey=="combustion");
        Assert.Equal(5,casts.Count(e=>e.AbilityKey=="scorch" && e.TimeSeconds<combustion.TimeSeconds));
    }

    [Fact]
    public void DeepFireRefreshesBlastWithoutRampingItsCost()
    {
        var r=Setup("fire");
        r.Talents.ArcanePointsSpent=16;
        r.Talents.FirePointsSpent=35;
        r.Talents.Ranks["arcane-blast"]=1;
        var casts=Starts(r);
        var blasts=casts.Where(e=>e.AbilityKey=="arcane-blast").ToArray();
        Assert.Equal(2,blasts.Length);
        Assert.True(blasts[1].TimeSeconds-blasts[0].TimeSeconds>=18m);
        Assert.Contains(casts,e=>e.AbilityKey=="fireball");
    }

    [Fact]
    public void FingersReactionDefersLanceButKeepsCasting()
    {
        var r=Setup("frost");
        r.Tuning.FingersOfFrostChancePercentPerRank=50m;
        // Isolate the configured reaction delay from projectile flight.
        r.ProjectileMode="instant";
        var instant=Starts(r);
        r.ProcReactionMilliseconds=250;
        var delayed=Starts(r);
        Assert.Equal("ice-lance",instant[1].AbilityKey);
        Assert.Equal("frostbolt",delayed[1].AbilityKey);
        Assert.Equal("ice-lance",delayed[2].AbilityKey);
        Assert.Equal(instant[1].TimeSeconds,delayed[1].TimeSeconds);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2001)]
    public void RejectInvalidReactionTime(int milliseconds)
    {
        var r=Setup("frost");
        r.ProcReactionMilliseconds=milliseconds;
        Assert.Throws<ArgumentException>(()=>MageAdaptiveRotation.Build(r));
    }
}
