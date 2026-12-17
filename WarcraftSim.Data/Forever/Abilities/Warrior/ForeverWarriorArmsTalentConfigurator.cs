using WarcraftSim.Core.Abilities;
using WarcraftSim.Data.Forever.Characters;

namespace WarcraftSim.Data.Forever.Abilities.Warrior;

/// <summary>
/// Apply Forever Warrior Impale to known critical direct-damage abilities.
/// Call this when assembling the warrior spellbook based on selected talents.
/// It deliberately does not alter auto-attacks or periodic bleed effects.
/// </summary>
public static class ForeverWarriorArmsTalentConfigurator
{
    public static void ApplyImpale(AbilityDefinition ability, int impaleRank, int deepWoundsRank = 0)
    {
        ArgumentNullException.ThrowIfNull(ability);
        ValidateRanks(impaleRank, deepWoundsRank);
        if (!string.Equals(ability.ClassKey, ForeverCharacterClassKeys.Warrior,
                StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Impale requires a Warrior ability.", nameof(ability));

        foreach (var effect in ability.Effects.Where(effect =>
            effect.EffectType == AbilityEffectTypes.DirectDamage && effect.CanCrit))
            SetImpaleBonus(effect, impaleRank);
    }

    internal static void ApplyImpaleToStrike(AbilityEffectDefinition effect, int impaleRank, int deepWoundsRank)
    {
        ValidateRanks(impaleRank, deepWoundsRank);
        SetImpaleBonus(effect, impaleRank);
    }

    private static void ValidateRanks(int impaleRank, int deepWoundsRank)
    {
        if (impaleRank is < 0 or > 2)
            throw new ArgumentOutOfRangeException(nameof(impaleRank));
        if (deepWoundsRank is < 0 or > 3)
            throw new ArgumentOutOfRangeException(nameof(deepWoundsRank));
        if (impaleRank > 0 && deepWoundsRank < 1)
            throw new InvalidOperationException("Forever 70707 Impale requires at least one Deep Wounds rank.");
    }

    private static void SetImpaleBonus(AbilityEffectDefinition effect, int impaleRank)
    {
        effect.BonusCriticalDamagePercent = impaleRank * 10m;
        effect.CriticalDamageBonusRequiredSourceAuraKeys.Clear();
        if (impaleRank == 0) return;
        effect.CriticalDamageBonusRequiredSourceAuraKeys.Add(ForeverWarriorAuraKeys.BattleStance);
        effect.CriticalDamageBonusRequiredSourceAuraKeys.Add(ForeverWarriorAuraKeys.DefensiveStance);
        effect.CriticalDamageBonusRequiredSourceAuraKeys.Add(ForeverWarriorAuraKeys.BerserkerStance);
    }
}
