using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Rulesets;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Shaman;

namespace WarcraftSim.Tests.Consolidated;

public sealed partial class CP175_ShamanClassWideMechanics
{
    [Theory]
    [InlineData("lightning-bolt", 50)]
    [InlineData("chain-lightning", 50)]
    [InlineData("earth-shock", 100)]
    public void CallOfThunderDiscountsOnlyLightningAfterConvection(string key, int percent)
    {
        var ranks = Elemental();
        var r = Request(ranks);
        ranks.Remove("call-of-thunder");
        var original = Book(Request(ranks)).Single(x => x.Key == key).ResourceCosts.Single().Amount;
        r.CustomPriority = [key];
        r.DurationSeconds = 10m;
        var spent = Events(Run(r), CombatEventType.ResourceChanged, key).First(e => e.Amount < 0m);
        Assert.Equal(-original * percent / 100m, spent.Amount);
    }

    [Theory]
    [InlineData("chain-lightning")]
    [InlineData("healing-wave")]
    [InlineData("lesser-healing-wave")]
    public void ReadyAndClearcastingHaveIndependentLifetimes(string first)
    {
        var r = Request(Merge(Elemental(), Enhancement()));
        var ctx = new SimulationContext(new SimulationRunOptions {
            Seed = 1, DurationSeconds = 40m, PrimaryActorKey = "shaman"
        });
        var actor = new SimulationActorState { Key = "shaman", Name = "Shaman", Level = 60, TeamKey = "raid" };
        actor.InitializeHealth(3000m);
        foreach (var spell in Book(r)) actor.AddAbility(spell);
        ctx.AddActor(actor);
        var auras = new AuraManager();
        var executor = new AbilityExecutor(auras, new SimpleCombatRollResolver(100m, 0m),
            new RulesetDamageMitigationResolver(new CombatRulesetDefinition { RulesetKey = "test", Version = "1" }));
        // A ten-second weapon makes six procs per minute deterministic.
        var reactive = new ForeverEnhancementShamanReactiveProcessor(actor.Key,
            new AutoAttackProcessor(executor), auras, r.Talents, r.Tuning, classWide: true, mainHandSpeed: 10m);
        var pricing = new ShamanClassWideCombatProcessor(actor, auras, executor, r.Talents, reactive);
        for (int i = 0; i < 5; i++)
            reactive.Process(ctx, new CombatEvent {
                Type = CombatEventType.Damage, SourceActorKey = actor.Key, AbilityKey = "main-hand-auto",
                WeaponHandKey = "main-hand", Amount = 1m
            });
        Assert.Contains(actor.ActiveAuras, x => x.Definition.Key == "maelstrom-ready");
        auras.ApplyAura(ctx, actor, new AuraDefinition {
            Key = "shaman-clearcasting", Name = "Elemental Focus", DurationSeconds = 15m
        }, actor.Key, "elemental-focus", "clearcasting");

        void Cast(string key)
        {
            var spell = actor.Abilities[key].Definition;
            pricing.Synchronize(ctx, actor, spell);
            if (ShamanClassWideCombatProcessor.IsLightning(key))
                Assert.Equal(0m, spell.ResourceCosts.Single().Amount);
            var execution = new AbilityExecutionState { AbilityKey = key, SourceActorKey = actor.Key };
            ctx.AddAbilityExecution(execution);
            void Dispatch(CombatEventType type)
            {
                var ev = new CombatEvent { Type = type, SourceActorKey = actor.Key,
                    AbilityKey = key, AbilityExecutionId = execution.Id };
                pricing.Process(ctx, ev);
                reactive.Process(ctx, ev);
            }
            Dispatch(CombatEventType.AbilityCastStarted);
            execution.TryClaimCastCompletion();
            Dispatch(CombatEventType.AbilityCastCompleted);
        }
        Cast(first);
        Assert.DoesNotContain(actor.ActiveAuras, x => x.Definition.Key == "maelstrom-ready");
        Assert.Equal(5, reactive.CurrentMaelstromStacks);
        Cast("lightning-bolt");
        Assert.Equal(0, reactive.CurrentMaelstromStacks);
        Assert.Equal(0, pricing.ClearcastingConsumed);
        Cast("chain-lightning");
        Assert.Equal(1, pricing.ClearcastingConsumed);
    }
}
