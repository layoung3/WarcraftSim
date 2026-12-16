using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageManaItemTests
{
    private static (SimulationActorState Actor,SimulationRunResult Run) Sim(decimal duration,
        decimal startingMana, string biome, params int[] ids)
    {
        var request = MageSimRequest.CreatePreset("fire");
        request.Talents.Ranks.Remove("arcane-mind");
        var gear = request.Character.Equipment;
        gear.Items.Clear();
        gear.Biome = biome;
        foreach (var id in ids)
            gear.Items.Add(new() {ItemId = id, SlotKey = $"trinket{gear.Items.Count + 1}"});
        var mage = new SimulationActorState { Key = "mage", Name = "Mage", TeamKey = "raid",
            Level = 60, MaximumHealth = 3000m };
        mage.InitializeHealth(3000m);
        mage.Stats.Set("intellect", 180m);
        mage.AddResource(new ResourceState("mana",5000m,startingMana));
        var context = new SimulationContext(new SimulationRunOptions {
            DurationSeconds = duration, PrimaryActorKey = mage.Key, CaptureTimeline = true
        });
        context.AddActor(mage);
        var items = new MageManaItemProcessor(request);
        var run = new SimulationEngine([items]).Run(context);
        items.WriteMetrics(run);
        return (mage,run);
    }

    [Theory]
    [InlineData("forest",63)]
    [InlineData("mountain",126)]
    [InlineData("Mountainous",126)]
    public void SecondWindTicksOnceASecondIncludingFinalTick(string biome,int amount)
    {
        var (actor,run) = Sim(11m,0m,biome,11819);
        var ticks = run.Timeline.Where(e => e.Type == CombatEventType.ResourceChanged).ToList();
        Assert.Equal(10,ticks.Count);
        for (int i = 0; i < ticks.Count; i++)
        {
            Assert.True(ticks[i].IsPeriodic);
            Assert.Equal((decimal)i+1m,ticks[i].TimeSeconds);
            Assert.Equal((decimal)amount,ticks[i].Amount);
        }
        Assert.Equal(amount*10m,actor.Resources["mana"].Current);
        Assert.Equal(amount*10m,run.CustomMetrics["equipment-second-wind@trinket1-resource"]);
    }

    [Fact]
    public void FullRestorationMustFitAndExpiredEncounterHasNoLastTick()
    {
        Assert.Equal(4000m,Sim(12m,4000m,"mountain",11819).Actor.Resources["mana"].Current);
        Assert.Equal(9m*40m,Sim(10m,0m,"",20525).Actor.Resources["mana"].Current);
        Assert.Equal(800m,Sim(191m,0m,"",20525).Actor.Resources["mana"].Current);
    }

    [Fact]
    public void SharedLockoutDelaysMindtapAndItsCapacityReturnsWithoutFreeMana()
    {
        var (actor,run) = Sim(21m,0m,"",11819,18371);
        var first = run.Timeline.First(e => e.EffectKey == "mindtap-talisman@trinket2");
        Assert.Equal(11m,first.TimeSeconds);
        Assert.Equal(120m,actor.Stats.Get("intellect"));
        Assert.Equal(4100m,actor.Resources["mana"].Maximum);
        Assert.Equal(1880m,actor.Resources["mana"].Current);
        var after = Sim(131m,0m,"",11819,18371).Actor;
        Assert.Equal(180m,after.Stats.Get("intellect"));
        Assert.Equal(5000m,after.Resources["mana"].Maximum);
        Assert.Equal(1880m,after.Resources["mana"].Current);
    }

    [Theory]
    [InlineData(7515,"off-hand","celestial-orb",400,1200)]
    [InlineData(11819,"trinket1","second-wind",630,630)]
    [InlineData(18371,"trinket1","mindtap-talisman",1250,1250)]
    [InlineData(20525,"trinket1","earthen-sigil",400,400)]
    public void EquippedMageReceivesRestorationExactlyOnce(int id,string slot,string key,int minimum,int maximum)
    {
        var r = MageSimRequest.CreatePreset("fire");
        r.Character.Equipment.Items = [new() { ItemId = id, SlotKey = slot }];
        r.Character.BaseStats.Set("intellect",300m);
        r.DurationSeconds = 15m;
        r.StartingManaPercent = 10m;
        r.UseEvocation = false;
        r.CustomPriority = ["fireball"];
        var run = new MageSimRunner().Run(r).Run;
        Assert.Equal(1m,run.CustomMetrics[$"equipment-{key}@{slot}-activations"]);
        Assert.InRange(run.CustomMetrics[$"equipment-{key}@{slot}-resource"],(decimal)minimum,(decimal)maximum);
    }
}
