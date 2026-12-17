using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

/// <summary>Rage gains and refunds for Warrior DPS. Extra white strikes
/// count as swings for Unbridled Wrath under the current raid rules.</summary>
public sealed class WarriorRageTalentProcessor : ICombatEventProcessor
{
    public const string AngerManagementEffectKey = "anger-management-tick";
    private readonly int _unbridledWrathRank;
    private readonly int _improvedBerserkerRageRank;

    private readonly bool _useRaidRotation;

    public WarriorRageTalentProcessor(int configuredRageTalentRank, int improvedBerserkerRageRank = 0,
        bool useRaidRotation = false)
    {
        if (configuredRageTalentRank is < 0 or > 5)
            throw new ArgumentOutOfRangeException(nameof(configuredRageTalentRank));
        _unbridledWrathRank = configuredRageTalentRank;
        _useRaidRotation = useRaidRotation;
        if (improvedBerserkerRageRank is < 0 or > 2)
            throw new ArgumentOutOfRangeException(nameof(improvedBerserkerRageRank));
        _improvedBerserkerRageRank = improvedBerserkerRageRank;
    }

    // Spell 12296 effect 1 grants 15 tenths per five seconds. The legacy
    // tooltip reads its two dummy effects (1 every 3 seconds) instead.
    public static void ScheduleAngerManagement(SimulationContext context, decimal durationSeconds,
        bool useRaidRotation)
    {
        var period = useRaidRotation ? 5m : 3m;
        for (var tick = period; tick < durationSeconds; tick += period)
            context.ScheduleEvent(new CombatEvent
            {
                TimeSeconds = tick, Type = CombatEventType.RotationDecision,
                SourceActorKey = "warrior", TargetActorKey = "target",
                EffectKey = AngerManagementEffectKey, IsInternal = true,
                Description = "Anger Management"
            });
    }

    public void Process(SimulationContext context, CombatEvent combatEvent)
    {
        if (!string.Equals(combatEvent.SourceActorKey, "warrior", StringComparison.OrdinalIgnoreCase)) return;
        if (combatEvent.Type == CombatEventType.RotationDecision &&
            combatEvent.IsInternal &&
            combatEvent.EffectKey == AngerManagementEffectKey)
        {
            GainRage(context, "warrior", "anger-management", _useRaidRotation ? 1.5m : 1m);
            return;
        }
        if (_improvedBerserkerRageRank > 0 &&
            combatEvent.Type == CombatEventType.AbilityCastCompleted &&
            combatEvent.AbilityKey == "berserker-rage")
        {
            GainRage(context, "warrior", "improved-berserker-rage", 5m * _improvedBerserkerRageRank);
            return;
        }
        // These single-hit strikes return 80% of the talent-adjusted
        // payment when avoided. Whirlwind has no per-target refund.
        if (combatEvent.Type == CombatEventType.Damage && !combatEvent.IsPeriodic &&
            combatEvent.AbilityKey is { } ability && CanRefund(ability, combatEvent.EffectKey) &&
            combatEvent.ResultKey is "miss" or "dodge" or "parry" &&
            context.GetActor("warrior") is { } warrior &&
            warrior.Abilities.TryGetValue(ability, out var strike))
        {
            var paid = strike.Definition.ResourceCosts.Where(c => c.ResourceKey == "rage").Sum(c => c.Amount);
            GainRage(context, "warrior", ability + "-refund", paid * .8m);
            return;
        }
        if (_unbridledWrathRank == 0 ||
            combatEvent.Type != CombatEventType.Damage ||
            combatEvent.IsPeriodic ||
            string.IsNullOrEmpty(combatEvent.WeaponHandKey) ||
            !IsSwingTimerAttack(combatEvent.AbilityKey) ||
            (combatEvent.Amount ?? 0m) <= 0m) return;
        // Percentage is sourced from the Forever client talent rank text.
        if (context.Random.NextDouble() < _unbridledWrathRank * 0.12d)
            GainRage(context, "warrior", "unbridled-wrath", 1m);
    }

    private bool CanRefund(string ability, string? effect) => (ability, effect) switch
    {
        ("mortal-strike" or "bloodthirst", "damage") => true,
        ("slam" or "overpower", "damage") or ("rend", "bleed") => _useRaidRotation,
        _ => false
    };

    private bool IsSwingTimerAttack(string? abilityKey) => abilityKey is not null &&
        (abilityKey.Equals("main-hand-auto", StringComparison.OrdinalIgnoreCase) ||
         abilityKey.Equals("off-hand-auto", StringComparison.OrdinalIgnoreCase) ||
         abilityKey.Equals("heroic-strike", StringComparison.OrdinalIgnoreCase) ||
         abilityKey.Equals("cleave", StringComparison.OrdinalIgnoreCase) ||
         _useRaidRotation && abilityKey is "windfury-totem-extra" or WarriorWeaponTalentProcessor.SwordExtraAttackKey);

    private static void GainRage(SimulationContext context, string sourceKey,
        string abilityKey, decimal requestedAmount)
    {
        var actor = context.GetActor(sourceKey);
        if (actor is null || !actor.IsAlive ||
            !actor.Resources.TryGetValue("rage", out var resource)) return;
        var gained = resource.Gain(requestedAmount);
        if (gained == 0m) return;
        context.EmitEvent(new CombatEvent
        {
            TimeSeconds = context.CurrentTimeSeconds,
            Type = CombatEventType.ResourceChanged,
            SourceActorKey = sourceKey, TargetActorKey = sourceKey,
            AbilityKey = abilityKey, Amount = gained,
            ResourceKey = "rage", ResourceTotalAfter = resource.Current,
            Description = $"{abilityKey} generated {gained} Rage."
        });
    }
}
