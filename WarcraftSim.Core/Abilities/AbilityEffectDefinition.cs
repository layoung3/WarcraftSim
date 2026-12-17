using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Simulation;

namespace WarcraftSim.Core.Abilities;

public sealed class AbilityEffectDefinition
{
    public string Key { get; set; } = "";

    public string EffectType { get; set; } = "";

    public string TargetType { get; set; } =
        AbilityTargetTypes.Enemy;

    public string? SchoolKey { get; set; }

    // Optional weapon-hand identity for hand-specific combat rules. This is
    // intentionally effect-level because abilities such as multi-weapon
    // strikes can contain separate main-hand and off-hand damage effects.
    public string? WeaponHandKey { get; set; }

    public string ResolutionType { get; set; } =
        CombatResolutionTypes.Spell;

    // Optional total attack/weapon skill stat used by ruleset-specific
    // contextual combat-roll formulas.
    public string? AttackSkillStatKey { get; set; }

    // Optional target-side defense skill stat used by ruleset-specific
    // contextual combat-roll formulas.
    public string? TargetDefenseSkillStatKey { get; set; }

    public string MitigationType { get; set; } =
        DamageMitigationTypes.None;

    public string ThreatOperation { get; set; } =
        ThreatManipulationOperationTypes.Add;

    // Optional threat operation performed by a taunt before the
    // forced-target override is applied. Null/blank means that the
    // taunt changes targeting only and leaves the threat table unchanged.
    public string? TauntThreatOperation { get; set; }

    public bool CanMiss { get; set; } = true;

    // These flags are explicit rather than inferred from resolution type.
    // Ruleset data decides which attacks can be dodged or parried.
    public bool CanBeDodged { get; set; }

    public bool CanBeParried { get; set; }

    // Block is a landed result that partially reduces damage rather than
    // fully avoiding the attack. Ruleset data decides which attacks can block.
    public bool CanBeBlocked { get; set; }

    // Classic-style white-melee special outcomes. These are only resolved
    // through a ruleset's single-roll attack table.
    public bool CanGlance { get; set; }

    public bool CanCrush { get; set; }

    public bool CanCrit { get; set; } = true;

    // Ability-specific critical modifiers; these are NOT actor-wide stats.
    // The critical damage bonus increases only the amount above a normal hit:
    // e.g. 2x base crit and 20% bonus => 2.2x (not 2.4x).
    public decimal BonusCriticalChancePercent { get; set; }

    public decimal BonusCriticalDamagePercent { get; set; }

    // Optional stance/form restriction on the critical damage bonus.
    // Empty means the bonus is unconditional. Any listed aura qualifies.
    public List<string> CriticalDamageBonusRequiredSourceAuraKeys { get; set; } = [];

    public decimal MinimumValue { get; set; }

    public decimal MaximumValue { get; set; }

    public string? ScalingStatKey { get; set; }

    public decimal ScalingCoefficient { get; set; }

    // Optional multiplicative damage adjustment applied after base/stat
    // scaling but before combat-result and mitigation handling. A stat key can
    // add a live percentage modifier (for example off-hand weapon damage).
    public decimal DamageMultiplier { get; set; } = 1m;

    public string? DamageMultiplierStatKey { get; set; }

    // Rolling damage derived from an already modified hit can opt out of
    // applying the target's vulnerabilities a second time on each tick.
    public bool SnapshotIncludesTargetVulnerabilities { get; set; }

    public bool IgnoreSourcePhysicalDamageBonus { get; set; }

    // Optional scaling from an additional resource amount consumed by the
    // same ability execution (for example Execute damage per extra Rage).
    public string? ConsumedResourceScalingKey { get; set; }

    public decimal ConsumedResourceScalingCoefficient { get; set; }

    // Most existing definitions treat ScalingCoefficient as a per-occurrence
    // value. Client-imported multi-tick effects can instead mark the
    // coefficient as the total contribution across all scheduled ticks.
    public string ScalingCoefficientMode { get; set; } =
        AbilityEffectScalingCoefficientModes.PerOccurrence;

    public decimal? DurationSeconds { get; set; }

    public decimal? TickIntervalSeconds { get; set; }

    // Periodic auras use a half-open lifetime by default. A ruleset or
    // ability can explicitly opt in to a regular tick that lands exactly
    // on the aura expiration boundary.
    public bool IncludeExpirationBoundaryTick { get; set; }

    public decimal TravelTimeSeconds { get; set; }
    public bool SnapshotAtLaunch { get; set; }

    // Only numeric cast state changes between casts. Shared definition
    // collections remain read-only throughout delivery.
    internal AbilityEffectDefinition AtLaunch(Stats.StatCollection stats)
    {
        var snapshot = (AbilityEffectDefinition)MemberwiseClone();
        if (!string.IsNullOrEmpty(ScalingStatKey))
        {
            var power = stats.Get(ScalingStatKey) * ScalingCoefficient;
            snapshot.MinimumValue += power;
            snapshot.MaximumValue += power;
            snapshot.ScalingStatKey = null;
            snapshot.ScalingCoefficient = 0m;
        }
        return snapshot;
    }

    public bool ApplyOnChannelTick { get; set; }

    public int MaxTargets { get; set; } = 1;

    public string? AuraKey { get; set; }
    // Optional generic aura healing-received modifier, applied at heal impact.
    // Neutral by default; preserves existing effect definitions.
    public decimal HealingReceivedMultiplier { get; set; } = 1m;

    public string? ResourceKey { get; set; }

    public string? AbsorbKey { get; set; }

    public AbsorbStackingMode AbsorbStackingMode { get; set; } =
        AbsorbStackingMode.Refresh;

    public string ResourceChangeOperation { get; set; } =
        ResourceChangeOperationTypes.Gain;

    public string HealthChangeOperation { get; set; } =
        HealthChangeOperationTypes.Heal;

    public bool ResourceAmountIsPercentOfMaximum { get; set; }

    // When removing an aura, restrict removal to instances originally
    // applied by the actor using this ability.
    public bool RemoveAuraOnlyFromSource { get; set; }

    public AuraStackingMode AuraStackingMode { get; set; } =
        AuraStackingMode.Refresh;

    public int MaxStacks { get; set; } = 1;

    public string? DependsOnEffectKey { get; set; }

    public string? DependencyCondition { get; set; }

    public string? CustomMechanicKey { get; set; }

    public List<string> Tags { get; set; } = [];
}
