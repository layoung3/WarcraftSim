using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageManualPriorityTests
{
    private static MageSimRequest Manual(string preset, params string[] actions)
    {
        var r=MageSimRequest.CreatePreset(preset);
        r.CustomPriority=actions.ToList();
        r.ProjectileMode="instant";
        r.BaseSpellHitPercent=100m;
        r.SpellCritPercent=0m;
        r.UseEvocation=false;
        r.DurationSeconds=15m;
        return r;
    }

    private static MageSimResponse Run(MageSimRequest request,int milliseconds)
    {
        var prior=SimulationInputTimingScope.AdditionalDelaySeconds;
        try
        {
            SimulationInputTimingScope.AdditionalDelaySeconds=milliseconds/1000m;
            return new MageSimRunner().Run(request);
        }
        finally { SimulationInputTimingScope.AdditionalDelaySeconds=prior; }
    }

    private static CombatEvent[] Casts(MageSimResponse result) => result.Run.Timeline
        .Where(e=>e.Type==CombatEventType.AbilityCastStarted && e.SourceActorKey=="mage").ToArray();

    [Theory]
    [InlineData(0,0)]
    [InlineData(3,80)]
    [InlineData(5,250)]
    public void ManualFireballHonorsAccelerantAndPaysInputDelayOnce(int rank,int milliseconds)
    {
        var r=Manual("fire","fireball");
        r.Talents.Ranks["accelerant"]=rank;
        var result=Run(r,milliseconds);
        var starts=Casts(result);
        Assert.True(starts.Length>=3);
        Assert.All(starts,e=>Assert.Equal("fireball",e.AbilityKey));
        var castTime=3.5m-.1m*rank;
        Assert.Equal(0m,starts[0].TimeSeconds);
        Assert.Equal(castTime,result.Run.Timeline.First(e=>e.Type==CombatEventType.AbilityCastCompleted &&
            e.AbilityKey=="fireball").TimeSeconds);
        for(var i=1;i<3;i++)
            Assert.Equal(castTime+milliseconds/1000m,starts[i].TimeSeconds-starts[i-1].TimeSeconds);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(125)]
    [InlineData(1000)]
    public void ExplicitInputDelayReplacesHttpDefaultAndLeavesFlightIndependent(int milliseconds)
    {
        var r=Manual("fire","fireball");
        r.Talents.Ranks["accelerant"]=5;
        r.InputLatencyMs=milliseconds;
        r.ProjectileMode="distance";
        r.ProjectileDistanceYards=18m;
        var result=Run(r,80);
        Assert.Equal(3m+milliseconds/1000m,Casts(result)[1].TimeSeconds);
        Assert.Equal(3.75m,result.Run.Timeline.First(e=>e.Type==CombatEventType.Damage &&
            e.AbilityKey=="fireball").TimeSeconds);
        Assert.Equal(milliseconds,result.Run.CustomMetrics["mage-input-delay-ms"]);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1001)]
    public void OutOfRangeInputDelayIsRejected(int milliseconds)
    {
        var r=Manual("fire","fireball");
        r.InputLatencyMs=milliseconds;
        Assert.Throws<ArgumentException>(()=>Run(r,80));
    }

    [Fact]
    public void ManualOffGlobalCooldownsRespectLatencyThenPresenceMakesOnlyOneFireballInstant()
    {
        var r=Manual("arcane","arcane-power","presence-of-mind","fireball");
        r.UseArcanePower=r.UsePresenceOfMind=false; // Adaptive toggles leave explicit actions alone.
        var result=Run(r,80);
        var starts=Casts(result);
        Assert.Equal(new[]{"arcane-power","presence-of-mind","fireball","fireball","fireball"},
            starts.Take(5).Select(e=>e.AbilityKey));
        Assert.Equal(new[]{0m,.08m,.16m,1.74m,4.82m},starts.Take(5).Select(e=>e.TimeSeconds));
        var completions=result.Run.Timeline.Where(e=>e.Type==CombatEventType.AbilityCastCompleted &&
            e.AbilityKey=="fireball").Take(2).Select(e=>e.TimeSeconds);
        Assert.Equal(new[]{.16m,4.74m},completions);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void ManualScorchStopsAtSelectedVulnerabilityStacksAndFallsThroughToFireball(int threshold)
    {
        var r=Manual("fire","scorch","fireball");
        r.Talents.Ranks["improved-scorch"]=3;
        r.PriorityConditions=[new(){AbilityKey="scorch",Conditions=[new(){
            ConditionType=RotationConditionTypes.TargetAuraStackCount,
            Key="mage-improved-scorch-vulnerability",RequireSourceOwnership=true,
            ComparisonOperator=RotationComparisonOperators.LessThan,Value=threshold
        }]}];
        var result=Run(r,80);
        var starts=Casts(result);
        Assert.Equal(threshold,result.Run.CustomMetrics["mage-improved-scorch-applications"]);
        Assert.All(starts.Take(threshold),e=>Assert.Equal("scorch",e.AbilityKey));
        Assert.Equal("fireball",starts[threshold].AbilityKey);
        Assert.True(result.DamageByAbility["fireball"]>0);
        r.Talents.Ranks["improved-scorch"]=0;
        var withoutTalent=Run(r,80);
        Assert.Equal(0m,withoutTalent.Run.CustomMetrics["mage-improved-scorch-applications"]);
        Assert.All(Casts(withoutTalent),e=>Assert.Equal("scorch",e.AbilityKey));
    }
}
