using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Abilities.Warrior;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverWarriorRaidTalentTests
{
    private static (SimulationContext context, SimulationActorState warrior) Setup()
    {
        var context = new SimulationContext(new SimulationRunOptions
        {
            Seed = 41001, DurationSeconds = 30m, PrimaryActorKey = "warrior"
        });
        var warrior = new SimulationActorState { Key = "warrior", Level = 60, TeamKey = "raid" };
        warrior.InitializeHealth(8000m);
        warrior.AddResource(new ResourceState("rage", 100m, 0m));
        context.AddActor(warrior);
        return (context, warrior);
    }

    private sealed class NoArmor : IDamageMitigationResolver
    {
        public DamageMitigationResult Resolve(SimulationContext context, SimulationActorState source,
            SimulationActorState target, AbilityDefinition ability, AbilityEffectDefinition effect, decimal rawAmount) =>
            DamageMitigationResult.Unmitigated(rawAmount);
    }

    [Theory]
    [InlineData(0, 10, 100)]
    [InlineData(1, 9, 115)]
    [InlineData(2, 8, 130)]
    public void BothWhirlwindHandsGainOnlyTheClosestEnemyBonus(int rank, int cooldown, int amount)
    {
        var (context, warrior) = Setup();
        var request = new WarriorSimRequest
        {
            UseRaidRotation = true, TalentMode = "tree",
            TalentRanks = new() { ["improved-whirlwind"] = rank, ["reckless-swings"] = 1 }
        };
        var whirlwind = ForeverWhirlwindFactory.CreateDualWield(100, 100, 2.4m, "main", 100, 100, 2.4m, "off");
        WarriorRaidTalentProcessor.Configure(request, warrior, whirlwind, 1689m);
        var swings = warrior.Abilities["reckless-swings"].Definition;
        Assert.Equal(15m, swings.CooldownSeconds);
        Assert.Equal(1m, swings.GlobalCooldownSeconds);
        Assert.Equal(422.25m, Assert.Single(swings.Effects).MinimumValue);
        Assert.Equal((decimal)cooldown, whirlwind.CooldownSeconds);
        var mitigation = WarriorRaidTalentProcessor.Mitigation(request, new NoArmor(), "boss");
        Assert.Equal(2, whirlwind.Effects.Count);
        foreach (var hand in whirlwind.Effects)
        {
            decimal Damage(string key) => mitigation.Resolve(context, warrior,
                new SimulationActorState { Key = key }, whirlwind, hand, 100m).FinalAmount;
            Assert.Equal((decimal)amount, Damage("boss"));
            Assert.Equal(100m, Damage("add"));
        }
        request.UseRaidRotation = false;
        Assert.False(WarriorRaidTalentProcessor.HasRecklessSwings(request));
        Assert.IsType<NoArmor>(WarriorRaidTalentProcessor.Mitigation(request, new NoArmor(), "boss"));
    }

    [Fact]
    public void RecklessSwingsUsesFourChargesAndOnePerCleaveEvenWhenAvoided()
    {
        var (context, warrior) = Setup();
        var processor = new WarriorRaidTalentProcessor();
        void Swing(string ability, decimal amount = 10m, Guid? cast = null) => processor.Process(context,
            new CombatEvent { Type = CombatEventType.Damage, SourceActorKey = warrior.Key,
                AbilityExecutionId = cast, AbilityKey = ability, Amount = amount });
        var activation = new CombatEvent { Type = CombatEventType.AbilityCastCompleted,
            SourceActorKey = warrior.Key, AbilityKey = "reckless-swings" };
        Swing("main-hand-auto");
        processor.Process(context, activation);
        Swing("bloodthirst");
        Swing("whirlwind");
        Swing("main-hand-auto", 0m);
        Assert.Equal(0m, warrior.Resources["rage"].Current);
        var cleave = Guid.NewGuid();
        Swing("cleave", 0m, cleave);
        Swing("cleave", 10m, cleave);
        Assert.Equal(5m, warrior.Resources["rage"].Current);
        Swing("heroic-strike", 0m);
        Swing("off-hand-auto");
        Swing("windfury-totem-extra");
        Swing("main-hand-auto");
        Assert.Equal(20m, warrior.Resources["rage"].Current);

        processor.Process(context, activation);
        context.ScheduleEvent(new CombatEvent { TimeSeconds = 8m, Type = CombatEventType.RotationDecision });
        while (context.TryGetNextEvent(out _)) { }
        Swing("main-hand-auto");
        Assert.Equal(20m, warrior.Resources["rage"].Current);
    }

    [Fact]
    public void RaidPrioritySpendsBaseHealthAndStopsBeforeAnUnaffordableActivation()
    {
        var build = ForeverWarriorRaidTalents.Presets.Single(p => p.Id == "fury-dual");
        var request = new WarriorSimRequest
        {
            UseRaidRotation = true, TalentMode = "tree", TalentRanks = new(build.TalentRanks),
            Preset = "fury", DualWield = true, IsTwoHanded = false, MaximumHealth = 844.5m,
            DurationSeconds = 32m, CaptureRepresentativeTimeline = true, Iterations = 1,
            MeleeHitPercent = 100m, TargetDodgePercent = 0m, UseBloodrage = false,
            MainHandSpeedSeconds = 2m, OffHandSpeedSeconds = 2m, OpeningAutoAttackSeconds = .1m
        };
        var run = new ForeverWarriorSimRunner().Run(request).Batch.RepresentativeRun;
        var events = run.Timeline.Where(e => e.AbilityKey == "reckless-swings").ToArray();
        Assert.Single(events, e => e.Amount == -422.25m);
        Assert.Equal(4, events.Count(e => e.Type == CombatEventType.ResourceChanged && e.Amount == 5m));
        Assert.False(run.Summary.PrimaryActorDied);
    }
}
