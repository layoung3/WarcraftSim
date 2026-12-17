using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Data.Forever.Characters;

namespace WarcraftSim.Data.Forever.Abilities.Warrior;

/// <summary>
/// Stance transitions implemented through generic self-aura and resource-cap
/// effects. Raid rules use Tactical Mastery (1310185) and Improved Tactical
/// Mastery (12295) with a one-second shared stance cooldown.
/// </summary>
public static class ForeverWarriorStanceFactory
{
    private static readonly string[] Stances =
    [
        ForeverWarriorAuraKeys.BattleStance,
        ForeverWarriorAuraKeys.DefensiveStance,
        ForeverWarriorAuraKeys.BerserkerStance
    ];

    // The earlier five-rank talent and today's three-rank talent both
    // retain up to 15 extra Rage. Preserve existing non-raid builds.
    public static decimal RetainedRage(int improvedTacticalMasteryRank, decimal baseRetainedRage,
        bool useRaidRotation)
    {
        if (improvedTacticalMasteryRank < 0 || improvedTacticalMasteryRank > (useRaidRotation ? 3 : 5))
            throw new ArgumentOutOfRangeException(nameof(improvedTacticalMasteryRank));
        if (baseRetainedRage < 0m)
            throw new ArgumentOutOfRangeException(nameof(baseRetainedRage));
        return baseRetainedRage + improvedTacticalMasteryRank * (useRaidRotation ? 5m : 3m);
    }

    public static AbilityDefinition Create(
        string stanceAuraKey,
        int improvedTacticalMasteryRank = 0,
        decimal baseRetainedRage = 0m,
        decimal globalCooldownSeconds = 1.5m,
        bool useRaidRotation = false)
    {
        if (!Stances.Contains(stanceAuraKey, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("Unknown Warrior stance.", nameof(stanceAuraKey));
        var retainedRage = RetainedRage(improvedTacticalMasteryRank, baseRetainedRage, useRaidRotation);
        if (globalCooldownSeconds < 0m)
            throw new ArgumentOutOfRangeException(nameof(globalCooldownSeconds));

        var effects = new List<AbilityEffectDefinition>
        {
            new()
            {
                Key = "retain-rage", EffectType = AbilityEffectTypes.ResourceChange,
                TargetType = AbilityTargetTypes.Self, ResourceKey = "rage",
                ResourceChangeOperation = ResourceChangeOperationTypes.Cap,
                ResolutionType = CombatResolutionTypes.AlwaysHits,
                CanMiss = false, CanCrit = false,
                MinimumValue = retainedRage,
                MaximumValue = retainedRage
            }
        };
        foreach (var stance in Stances.Where(stance =>
                     !string.Equals(stance, stanceAuraKey, StringComparison.OrdinalIgnoreCase)))
        {
            effects.Add(new AbilityEffectDefinition
            {
                Key = $"remove-{stance}", EffectType = AbilityEffectTypes.RemoveAura,
                TargetType = AbilityTargetTypes.Self, AuraKey = stance,
                ResolutionType = CombatResolutionTypes.AlwaysHits,
                CanMiss = false, CanCrit = false
            });
        }
        effects.Add(new AbilityEffectDefinition
        {
            Key = "activate-stance", EffectType = AbilityEffectTypes.ApplyAura,
            TargetType = AbilityTargetTypes.Self, AuraKey = stanceAuraKey,
            DurationSeconds = 86400m,
            ResolutionType = CombatResolutionTypes.AlwaysHits,
            CanMiss = false, CanCrit = false
        });

        return new AbilityDefinition
        {
            Key = $"enter-{stanceAuraKey}", Name = $"Enter {stanceAuraKey}",
            ClassKey = ForeverCharacterClassKeys.Warrior,
            // Stances have a shared cooldown independent of ability GCD.
            IsOffGlobalCooldown = true,
            GlobalCooldownSeconds = 0m,
            SharedCooldownGroupKey = "warrior-stance",
            SharedCooldownSeconds = useRaidRotation ? 1m : globalCooldownSeconds,
            ForbiddenSourceAuraKeys = [stanceAuraKey],
            Effects = effects
        };
    }
}
