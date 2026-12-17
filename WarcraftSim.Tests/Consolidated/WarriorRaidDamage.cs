using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Abilities.Warrior;
using WarcraftSim.Data.Forever.Combat;

namespace WarcraftSim.Tests.Consolidated;

public sealed class WarriorRaidDamage
{
    private static (SimulationContext Context, SimulationActorState Actor) Setup()
    {
        var context = new SimulationContext(new SimulationRunOptions
        {
            DurationSeconds = 20m, Seed = 41001, PrimaryActorKey = "warrior", CaptureTimeline = true
        });
        var actor = new SimulationActorState { Key = "warrior", Name = "Warrior", TeamKey = "raid", Level = 60 };
        actor.InitializeHealth(10000m);
        actor.AddResource(new ResourceState("rage", 100m, 100m));
        context.AddActor(actor);
        var target = new SimulationActorState { Key = "target", Name = "Target", TeamKey = "boss", Level = 63 };
        target.InitializeHealth(100000m);
        context.AddActor(target);
        return (context, actor);
    }

    private static CombatEvent Crit(decimal time, string hand) => new()
    {
        SourceActorKey = "warrior", TargetActorKey = "target", Amount = 100m, IsCritical = true,
        AbilityKey = "whirlwind", Type = CombatEventType.Damage, WeaponHandKey = hand, TimeSeconds = time,
        ResolutionType = ForeverCombatResolutionTypes.PlayerMeleeSpecial,
        EffectDeliveryType = CombatEffectDeliveryType.Direct
    };

    [Fact]
    public void DeepWoundsRollsBothHandsOnFirstTickClockWithoutPhysicalBonuses()
    {
        var (context, actor) = Setup();
        actor.AddCriticalStrikeRollingDamageProc(
            ForeverDeepWoundsFactory.Create(3, 90m, 110m, 40m, 60m, raidRotation: true));
        actor.Stats.Set("physical-damage-bonus-percent", 26m);
        var auras = new AuraManager();
        var executor = new AbilityExecutor(auras, new SimpleCombatRollResolver(),
            new RulesetDamageMitigationResolver(ForeverCombatRulesetFactory.Create()));
        var run = new SimulationEngine([auras, executor, new CriticalStrikeRollingDamageProcessor(auras)])
            .Run(context, c =>
            {
                c.EmitEvent(Crit(0m, WeaponHandKeys.MainHand));
                c.ScheduleEvent(Crit(2m, WeaponHandKeys.OffHand));
                c.ScheduleEvent(Crit(4m, WeaponHandKeys.MainHand));
            });
        var ticks = run.Timeline.Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "deep-wounds").ToList();
        Assert.Equal(new[] { 3m, 6m, 9m, 12m, 15m }, ticks.Select(t => t.TimeSeconds));
        Assert.Equal(22.5m, ticks[0].Amount);
        Assert.Equal(150m, ticks.Sum(t => t.Amount));
    }

    [Fact]
    public void ThreeFlurryChargesMultiplyExistingHasteAndExpireOnThirdSwing()
    {
        var (context, actor) = Setup();
        actor.Stats.Set(ForeverCombatStatKeys.HastePercent, 10m);
        var executor = new AbilityExecutor(new AuraManager(), new SimpleCombatRollResolver(),
            new RulesetDamageMitigationResolver(ForeverCombatRulesetFactory.Create()));
        var autos = new AutoAttackProcessor(executor, new ForeverAutoAttackTimingProvider());
        var main = ForeverWarriorAutoAttackFactory.CreateOneHandedMainHand(
            "main-hand-auto", "Main hand", 100m, 100m, 2m, "main-hand-weapon-skill");
        var talents = new WarriorWeaponTalentProcessor(new WarriorSimRequest
        {
            UseRaidRotation = true, TalentMode = "tree", TalentRanks = new() { ["flurry"] = 3 }
        }, autos, executor, main, null);
        Assert.True(autos.Start(context, "warrior", "target", main, 2.6m));
        talents.Process(context, Crit(0m, WeaponHandKeys.OffHand));
        var swing = actor.AutoAttacks[main.Key];
        Assert.Equal(2m, swing.NextSwingAtSeconds);
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(43m, actor.Stats.Get(ForeverCombatStatKeys.HastePercent));
            talents.Process(context, new CombatEvent
            {
                SourceActorKey = actor.Key, AbilityKey = main.Key, Type = CombatEventType.AutoAttackSwing,
                AutoAttackInstanceId = swing.InstanceId
            });
        }
        Assert.Equal(10m, actor.Stats.Get(ForeverCombatStatKeys.HastePercent));
        Assert.Equal(2.6m, swing.NextSwingAtSeconds);
    }

    [Fact]
    public void BloodthrillEligibilityIsNarrowerThanDodgeEligibility()
    {
        var opportunity = ForeverOverpowerFactory.CreateOpportunity(2, raidRotation: true);
        Assert.Equal(20m, opportunity.ProcChancePercent);
        Assert.Equal(5m, opportunity.ProcWindowSeconds);
        Assert.Contains("heroic-strike", opportunity.ProcAbilityKeys);
        Assert.DoesNotContain("mortal-strike", opportunity.ProcAbilityKeys);
        Assert.Contains(ForeverCombatResolutionTypes.PlayerMeleeSpecial, opportunity.EligibleResolutionTypes);
    }
}
