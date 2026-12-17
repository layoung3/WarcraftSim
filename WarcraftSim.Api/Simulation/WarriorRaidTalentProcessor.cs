using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Abilities.Warrior;

namespace WarcraftSim.Api.Simulation;

/// <summary>Forever spells 1329555 / 1329554 and Improved Whirlwind (1310315).</summary>
public sealed class WarriorRaidTalentProcessor : ICombatEventProcessor
{
    public const string RecklessSwings = "reckless-swings";
    private const decimal HealthFraction = .25m;
    private int _charges;
    private decimal _expires;
    private Guid? _lastCleave;
    private decimal? _lastCleaveTime;

    private static int Rank(WarriorSimRequest request, string key) =>
        request.UseRaidRotation ? ForeverWarriorTalentCatalog.Rank(request, key) : 0;

    public static bool HasRecklessSwings(WarriorSimRequest request) => Rank(request, RecklessSwings) > 0;

    public static void Configure(WarriorSimRequest request, SimulationActorState warrior,
        AbilityDefinition whirlwind, decimal baseHealth)
    {
        whirlwind.CooldownSeconds = ForeverWhirlwindFactory.CooldownSeconds - Rank(request, "improved-whirlwind");
        if (!HasRecklessSwings(request)) return;
        warrior.AddAbility(new AbilityDefinition
        {
            Key = RecklessSwings, Name = "Reckless Swings", ClassKey = "warrior",
            CooldownSeconds = 15m, GlobalCooldownSeconds = 1m,
            Effects =
            [
                new AbilityEffectDefinition
                {
                    Key = "health-cost", EffectType = AbilityEffectTypes.HealthChange,
                    TargetType = AbilityTargetTypes.Self, ResolutionType = CombatResolutionTypes.AlwaysHits,
                    CanCrit = false, CanMiss = false,
                    MinimumValue = baseHealth * HealthFraction, MaximumValue = baseHealth * HealthFraction,
                    HealthChangeOperation = HealthChangeOperationTypes.Damage
                }
            ]
        });
    }

    public static RotationEntry RecklessSwingsEntry(WarriorSimRequest request, int priority, decimal baseHealth) =>
        new()
        {
            AbilityKey = RecklessSwings, Priority = priority,
            Conditions =
            [
                new RotationConditionDefinition
                {
                    ConditionType = RotationConditionTypes.SourceHealthPercent,
                    ComparisonOperator = RotationComparisonOperators.GreaterThan,
                    Value = Math.Min(100m, baseHealth * HealthFraction * 100m / request.MaximumHealth)
                }
            ]
        };

    public static IDamageMitigationResolver Mitigation(WarriorSimRequest request,
        IDamageMitigationResolver fallback, string primaryTarget) =>
        Rank(request, "improved-whirlwind") is > 0 and var rank
            ? new ImprovedWhirlwind(fallback, primaryTarget, rank) : fallback;

    // The raid rotation hits the boss first with each hand. Preserve the per-hand
    // armor and Weaponmaster calculations and leave secondary hits untouched.
    private sealed class ImprovedWhirlwind(IDamageMitigationResolver fallback,
        string primaryTarget, int rank) : IDamageMitigationResolver
    {
        public DamageMitigationResult Resolve(SimulationContext context, SimulationActorState source,
            SimulationActorState target, AbilityDefinition ability, AbilityEffectDefinition effect, decimal rawAmount)
        {
            if (source.Key == "warrior" && target.Key == primaryTarget &&
                ability.Key == ForeverWhirlwindFactory.AbilityKey && effect.EffectType == AbilityEffectTypes.DirectDamage)
                rawAmount *= 1m + .15m * rank;
            return fallback.Resolve(context, source, target, ability, effect, rawAmount);
        }
    }

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (ev.SourceActorKey != "warrior") return;
        if (ev.Type == CombatEventType.AbilityCastCompleted && ev.AbilityKey == RecklessSwings)
        {
            _charges = 4;
            _expires = context.CurrentTimeSeconds + 8m;
            _lastCleave = null;
            _lastCleaveTime = null;
            return;
        }
        if (_charges == 0 || context.CurrentTimeSeconds >= _expires ||
            ev.Type != CombatEventType.Damage || ev.IsPeriodic ||
            context.GetActor("warrior") is not { IsAlive: true } warrior ||
            !warrior.Resources.TryGetValue("rage", out var rage)) return;

        // EV-0138: one charge per queued special, even if avoided. Ordinary
        // swings need to land. Instant attacks such as Bloodthirst never count.
        switch (ev.AbilityKey)
        {
            case "cleave":
                if (ev.AbilityExecutionId is { } id ? id == _lastCleave : _lastCleaveTime == context.CurrentTimeSeconds)
                    return;
                _lastCleave = ev.AbilityExecutionId;
                _lastCleaveTime = context.CurrentTimeSeconds;
                break;
            case "heroic-strike":
                break;
            case "main-hand-auto" or "off-hand-auto" or "windfury-totem-extra" or WarriorWeaponTalentProcessor.SwordExtraAttackKey:
                if (ev.Amount is not > 0m) return;
                break;
            default:
                return;
        }
        _charges--;
        var gained = rage.Gain(5m);
        if (gained <= 0m) return;
        context.EmitEvent(new CombatEvent
        {
            TimeSeconds = context.CurrentTimeSeconds, Type = CombatEventType.ResourceChanged,
            SourceActorKey = warrior.Key, TargetActorKey = warrior.Key, AbilityKey = RecklessSwings,
            ResourceKey = "rage", Amount = gained, ResourceTotalAfter = rage.Current,
            Description = $"Reckless Swings generated {gained} Rage ({_charges} charges left)."
        });
    }
}
