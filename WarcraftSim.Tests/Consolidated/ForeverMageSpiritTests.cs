using System.Text.Json;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageSpiritTests
{
    private static MageSimRequest Setup(decimal spirit)
    {
        var r=MageSimRequest.CreatePreset("arcane");
        r.Character.BaseStats.Set("spirit",spirit);
        r.Character.BaseStats.Set("mp5",10m);
        r.StartingManaPercent=0;
        r.CustomPriority=["fireball"];
        r.UseEvocation=false;
        r.InputLatencyMs=0;
        r.DurationSeconds=2m;
        return r;
    }

    [Theory]
    [InlineData(0,0)]
    [InlineData(36,9)]
    [InlineData(50,12.5)]
    [InlineData(136,23.25)]
    public void DefaultUsesEffectiveSpiritAndIndependentMp5(int spirit,double perSecond)
    {
        var r=Setup(spirit);
        Assert.Null(r.Tuning.ManaRegenPerSecond);
        var sim=new MageSimRunner().Run(r);
        Assert.Equal((decimal)perSecond,sim.Run.CustomMetrics["mage-spirit-regen-per-second"]);
        Assert.Equal(2m*((decimal)perSecond+2m),sim.EndingMana);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(100)]
    public void NumericOverrideSurvivesExportIncludingZero(int rate)
    {
        var r=Setup(136);
        r.Tuning.ManaRegenPerSecond=rate;
        var saved=JsonSerializer.Deserialize<MageSimRequest>(JsonSerializer.Serialize(r))!;
        Assert.Equal(2m*(rate+2m),new MageSimRunner().Run(saved).EndingMana);
    }

    [Fact]
    public void ConsumableSpiritCanCrossTheFiftyPointBoundary()
    {
        var r=Setup(36);
        r.ExternalModifiers.Consumables=["crystal-force"];
        var sim=new MageSimRunner().Run(r);
        Assert.Equal(66m,sim.Run.CustomMetrics["mage-spirit-at-pull"]);
        Assert.Equal(14.5m,sim.Run.CustomMetrics["mage-spirit-regen-per-second"]);
    }

    [Fact]
    public void EvocationOwnsAllSpiritDuringItsChannelAndLeavesMp5Running()
    {
        var r=Setup(136);
        r.DurationSeconds=10m;
        r.UseEvocation=true;
        var sim=new MageSimRunner().Run(r);
        var ticks=sim.Run.Timeline.Where(e=>e.AbilityKey=="evocation" &&
            e.Type==CombatEventType.ResourceChanged && e.Amount>0m).ToList();
        Assert.Equal(4,ticks.Count);
        Assert.All(ticks,e=>Assert.Equal(23.25m*16m*2m,e.Amount));
        Assert.Equal(8m*23.25m*16m+10m*2m+2m*23.25m,sim.EndingMana);
    }
}
