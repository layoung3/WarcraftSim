using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Data.Forever.Characters;
using WarcraftSim.Data.Forever.Combat;

namespace WarcraftSim.Data.Forever.Abilities.Warrior;

/// <summary>
/// Forever 71427 Spearing Strike (1310222), 75% normalized main-hand
/// weapon damage, doubled against Giants and Dragonkin.
/// The instant attack uses the already tested normalized AP contribution and
/// single-roll melee profile. Encounter target category must be explicit.
/// </summary>
public static class ForeverSpearingStrikeFactory
{
    public const string AbilityKey = "spearing-strike";

    public static AbilityDefinition Create(
        decimal minimumWeaponDamage, decimal maximumWeaponDamage,
        decimal normalizedWeaponSpeed, string weaponSkillKey,
        bool creatureBonus)
    {
        if (minimumWeaponDamage < 0m || maximumWeaponDamage < minimumWeaponDamage ||
            normalizedWeaponSpeed <= 0m || string.IsNullOrWhiteSpace(weaponSkillKey))
            throw new ArgumentException("Invalid Spearing Strike weapon configuration.");
        var fraction = creatureBonus ? 1.50m : 0.75m;
        var effect = new AbilityEffectDefinition
        {
            Key = "damage", EffectType = AbilityEffectTypes.DirectDamage,
            TargetType = AbilityTargetTypes.Enemy,
            WeaponHandKey = WeaponHandKeys.MainHand,
            MinimumValue = fraction * minimumWeaponDamage,
            MaximumValue = fraction * maximumWeaponDamage,
            ScalingStatKey = ForeverCombatStatKeys.AttackPower,
            ScalingCoefficient = fraction * normalizedWeaponSpeed /
                ForeverAutoAttackFactory.AttackPowerPerWeaponDamagePerSecond,
            MitigationType = DamageMitigationTypes.Armor
        };
        ForeverMeleeAttackProfiles.Apply(effect,
            ForeverMeleeAttackProfiles.PlayerSpecial, weaponSkillKey);
        return new AbilityDefinition
        {
            Key = AbilityKey,
            Name = "Spearing Strike",
            ClassKey = ForeverCharacterClassKeys.Warrior,
            RequiredLevel = 25,
            CooldownSeconds = 15m,
            GlobalCooldownSeconds = 1.5m,
            RequiredSourceAuraKeys = [ForeverWarriorAuraKeys.BattleStance],
            ResourceCosts = [],
            // EV-0305 observed rage even on dodge and parry. Model the
            // energize as a self effect before the independent weapon roll.
            Effects =
            [
                new AbilityEffectDefinition
                {
                    Key = "spearing-strike-rage",
                    EffectType = AbilityEffectTypes.ResourceChange,
                    TargetType = AbilityTargetTypes.Self,
                    ResolutionType = CombatResolutionTypes.AlwaysHits,
                    CanMiss = false, CanCrit = false,
                    ResourceKey = "rage",
                    ResourceChangeOperation = ResourceChangeOperationTypes.Gain,
                    MinimumValue = 15m, MaximumValue = 15m
                },
                effect
            ]
        };
    }
}
