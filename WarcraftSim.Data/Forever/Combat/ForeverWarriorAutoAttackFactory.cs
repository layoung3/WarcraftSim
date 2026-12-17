using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Data.Forever.Combat;

/// <summary>
/// Creates Warrior basic attacks with the normalized Rage generation currently
/// observed in the Forever beta. The baseline coefficients are isolated here
/// because they are server behavior rather than generic weapon rules.
/// </summary>
public static class ForeverWarriorAutoAttackFactory
{
    public const string RageResourceKey = "rage";

    // Current beta combat-log observations. These are intentionally kept in
    // Forever data rather than the generic simulation engine.
    public const decimal OneHandedMainHandRagePerSecond = 3.46m;
    public const decimal TwoHandedMainHandRagePerSecond = 4.50m;
    public const decimal OffHandRagePerSecond = 1.73m;

    // EV-0053 (October 9–14) supersedes the earlier partial two-hand
    // critical bonus. Each hand doubles its entire normalized swing grant.
    public const decimal OneHandedCriticalBonusRagePerSecond = OneHandedMainHandRagePerSecond;
    public const decimal TwoHandedCriticalBonusRagePerSecond = TwoHandedMainHandRagePerSecond;
    public const decimal OffHandCriticalBonusRagePerSecond = OffHandRagePerSecond;

    public static AutoAttackDefinition CreateOneHandedMainHand(
        string key,
        string name,
        decimal minimumWeaponDamage,
        decimal maximumWeaponDamage,
        decimal weaponSpeedSeconds,
        string attackSkillStatKey)
    {
        var definition =
            ForeverAutoAttackFactory.CreatePlayerMelee(
                key,
                name,
                minimumWeaponDamage,
                maximumWeaponDamage,
                weaponSpeedSeconds,
                attackSkillStatKey
            );

        AddNormalizedRage(
            definition,
            OneHandedMainHandRagePerSecond,
            OneHandedCriticalBonusRagePerSecond
        );

        return definition;
    }

    public static AutoAttackDefinition CreateTwoHandedMainHand(
        string key,
        string name,
        decimal minimumWeaponDamage,
        decimal maximumWeaponDamage,
        decimal weaponSpeedSeconds,
        string attackSkillStatKey)
    {
        var definition =
            ForeverAutoAttackFactory.CreatePlayerMelee(
                key,
                name,
                minimumWeaponDamage,
                maximumWeaponDamage,
                weaponSpeedSeconds,
                attackSkillStatKey
            );

        AddNormalizedRage(
            definition,
            TwoHandedMainHandRagePerSecond,
            TwoHandedCriticalBonusRagePerSecond
        );

        return definition;
    }

    public static AutoAttackDefinition CreateDualWieldMainHand(
        string key,
        string name,
        decimal minimumWeaponDamage,
        decimal maximumWeaponDamage,
        decimal weaponSpeedSeconds,
        string attackSkillStatKey)
    {
        var definition =
            ForeverAutoAttackFactory.CreatePlayerDualWieldMainHand(
                key,
                name,
                minimumWeaponDamage,
                maximumWeaponDamage,
                weaponSpeedSeconds,
                attackSkillStatKey
            );

        AddNormalizedRage(
            definition,
            OneHandedMainHandRagePerSecond,
            OneHandedCriticalBonusRagePerSecond
        );

        return definition;
    }

    public static AutoAttackDefinition CreateDualWieldOffHand(
        string key,
        string name,
        decimal minimumWeaponDamage,
        decimal maximumWeaponDamage,
        decimal weaponSpeedSeconds,
        string attackSkillStatKey,
        int dualWieldSpecializationRank = 0)
    {
        if (dualWieldSpecializationRank is < 0 or > 5)
            throw new ArgumentOutOfRangeException(nameof(dualWieldSpecializationRank));
        var definition =
            ForeverAutoAttackFactory.CreatePlayerDualWieldOffHand(
                key,
                name,
                minimumWeaponDamage,
                maximumWeaponDamage,
                weaponSpeedSeconds,
                attackSkillStatKey
            );

        // 23584 effect 2 modifies the off-hand grant independently of
        // effect 1's damage bonus. A critical swing doubles the entire grant.
        var multiplier = 1m + .10m * dualWieldSpecializationRank;
        AddNormalizedRage(
            definition,
            OffHandRagePerSecond * multiplier,
            OffHandCriticalBonusRagePerSecond * multiplier
        );

        return definition;
    }

    private static void AddNormalizedRage(
        AutoAttackDefinition definition,
        decimal ragePerSecond,
        decimal criticalBonusRagePerSecond)
    {
        definition.ResourceGenerations.Add(
            new AutoAttackResourceGenerationDefinition
            {
                ResourceKey = RageResourceKey,
                AmountPerLandedSwing =
                    definition.SwingIntervalSeconds *
                    ragePerSecond,
                CriticalMultiplier = 1m,
                CriticalBonusAmountPerLandedSwing =
                    definition.SwingIntervalSeconds *
                    criticalBonusRagePerSecond
            }
        );
    }
}
