using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Items;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageManaTimingTests
{
    private const string Potion = ForeverCombatItemCatalog.MajorManaPotion;
    private const string Ruby = ForeverCombatItemCatalog.ManaRuby;
    private const string Rune = ForeverCombatItemCatalog.DarkRune;

    private static (CombatUseItemProcessor Scheduler, CombatEvent[] Gains) Sim(
        CombatUseItemsOptions inventory, decimal missing, bool stone = false,
        decimal duration = 10m, decimal health = 5000m)
    {
        var context = new SimulationContext(new SimulationRunOptions {
            DurationSeconds = duration, CaptureTimeline = true, PrimaryActorKey = "mage"
        });
        var actor = new SimulationActorState { Key="mage", Name="Mage", Level=60, TeamKey="raid" };
        actor.InitializeHealth(5000m,health);
        actor.AddResource(new ResourceState("mana",10000m,10000m-missing));
        if (stone) actor.Stats.Set("mage-potion-bonus-percent",20m);
        context.AddActor(actor);
        var boss = new SimulationActorState { Key="target",Name="Boss",Level=63,TeamKey="enemy" };
        boss.InitializeHealth(100000m);
        context.AddActor(boss);
        var auras = new AuraManager();
        var executor = new AbilityExecutor(auras,new SimpleCombatRollResolver(),
            new RulesetDamageMitigationResolver(new()));
        var items = new CombatUseItemProcessor(inventory,executor,actor,"target","mage");
        var run = new SimulationEngine([executor,auras,items]).Run(context,ctx =>
            ctx.ScheduleEvent(new CombatEvent { Type=CombatEventType.RotationDecision,
                SourceActorKey="mage",TargetActorKey="target" }));
        return (items,run.Timeline.Where(e => e.Type == CombatEventType.ResourceChanged &&
            e.ResourceKey == "mana" && e.Amount > 0m).ToArray());
    }

    [Theory]
    [InlineData(true,false,2250)]
    [InlineData(false,false,2250)]
    [InlineData(true,true,2700)]
    [InlineData(false,true,2700)]
    public void BothModesRequireFullBoostedRollEvenOnLegacyBuilds(bool manual,bool stone,int max)
    {
        var options = new CombatUseItemsOptions {
            MajorManaPotionCharges=1, MajorManaPotionBelowManaPercent=manual ? 0 : 100,
            RestorationPolicy="legacy-half-mean",
            ManaItemTimings=manual ? [new(Potion,3.25m)] : []
        };
        var blocked = Sim(options,max-1,stone);
        Assert.Empty(blocked.Gains);
        Assert.Equal(1,blocked.Scheduler.Remaining[Potion]);
        var ok = Sim(options,max,stone);
        var gain = Assert.Single(ok.Gains);
        Assert.Equal(manual ? 3.25m : 0m,gain.TimeSeconds);
        Assert.InRange(gain.Amount!.Value,max*.6m,(decimal)max);
        Assert.Equal(0,ok.Scheduler.Remaining[Potion]);
    }

    [Fact]
    public void RequestsWakeIdleActorAndRetryAtActualCooldownWithoutUsingSpareCharges()
    {
        var options = new CombatUseItemsOptions {
            MajorManaPotionCharges=3, MajorManaPotionBelowManaPercent=100m,
            ManaItemTimings=[new(Potion,20m),new(Potion,12.5m)]
        };
        var result = Sim(options,10000m,duration:300m);
        Assert.Equal(new[] {12.5m,132.5m},result.Gains.Select(e=>e.TimeSeconds).ToArray());
        Assert.Equal(1,result.Scheduler.Remaining[Potion]);
    }

    [Fact]
    public void SimultaneousAttemptsCannotSpendAgainstTheSameDeficit()
    {
        var options = new CombatUseItemsOptions {
            ManaRubyCharges=1, MajorManaPotionCharges=1,
            ManaItemTimings=[new(Potion,0m),new(Ruby,0m)]
        };
        var result = Sim(options,2250m);
        Assert.Equal(Potion,Assert.Single(result.Gains).AbilityKey);
        Assert.Equal(1,result.Scheduler.Remaining[Ruby]);
    }

    [Fact]
    public void RuneHealthReserveAndDisabledInventoryStillApply()
    {
        var options = new CombatUseItemsOptions {
            DarkRuneCharges=1, ManaItemTimings=[new(Rune,1m),new(Ruby,1m)],
            DisabledItemKeys=[Ruby]
        };
        Assert.Empty(Sim(options,5000m,health:2200m).Gains);
        Assert.Equal(Rune,Assert.Single(Sim(options,5000m,health:2201m).Gains).AbilityKey);
    }

    [Fact]
    public void EarlyManualUseWaitsForEnoughCompletedSpellCosts()
    {
        var request = MageSimRequest.CreatePreset("fire");
        request.DurationSeconds=30m;
        request.CustomPriority=["fireball"];
        request.UseEvocation=false;
        request.CombatItems=new() { ManaRubyCharges=1,ManaRubyBelowManaPercent=0m,
            ManaItemTimings=[new(Ruby,0.5m)] };
        var run = new MageSimRunner().Run(request);
        var gain = Assert.Single(run.Run.Timeline,e=>e.AbilityKey==Ruby &&
            e.Type==CombatEventType.ResourceChanged && e.Amount>0m);
        Assert.True(gain.TimeSeconds > 0.5m);
        Assert.True(run.MaximumMana - (gain.ResourceTotalAfter - gain.Amount) >= 1200m);
    }

    [Fact]
    public void RejectsUnknownInvalidOrUnpreparedRequests()
    {
        foreach(var timing in new ManaItemTiming[] { new("fireball",1m),new(Ruby,-1m),new(Rune,1m) })
            Assert.Throws<ArgumentException>(()=>new CombatUseItemsOptions {
                ManaRubyCharges=1,ManaItemTimings=[timing]
            }.Validate("mage"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RobeWaitsForPotionGemAndSafeRuneAndFitsItsEntireRoll(bool dark)
    {
        var r=MageSimRequest.CreatePreset("fire");
        r.Character.Equipment.Items.Add(new() { SlotKey="chest", ItemId=14152 });
        r.Character.BaseStats.Set("health",10000m);
        r.DurationSeconds=115;
        r.UseEvocation=false;
        r.CustomPriority=["fireball"];
        r.CombatItems=new() {
            ManaRubyCharges=1,ManaCitrineCharges=1,MajorManaPotionCharges=2,
            MajorManaPotionBelowManaPercent=100,
            DarkRuneCharges=dark?1:0,DemonicRuneCharges=dark?0:1,RuneBelowManaPercent=80
        };
        var sim=new MageSimRunner().Run(r);
        var mana=sim.Run.Timeline.Where(e=>e.Type==CombatEventType.ResourceChanged &&
            e.ResourceKey=="mana" && e.Amount>0m).ToArray();
        var robe=Assert.Single(mana,e=>e.AbilityKey=="equipment-robe-of-archmage-mana@chest");
        Assert.True(sim.MaximumMana-(robe.ResourceTotalAfter-robe.Amount)>=625m);
        foreach (var key in new[]{Potion,Ruby,dark?Rune:ForeverCombatItemCatalog.DemonicRune})
            Assert.True(Assert.Single(mana,e=>e.AbilityKey==key).TimeSeconds<robe.TimeSeconds,key);
    }
}
