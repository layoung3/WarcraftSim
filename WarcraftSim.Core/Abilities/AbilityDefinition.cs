using WarcraftSim.Core.GameData;

namespace WarcraftSim.Core.Abilities;

public sealed class AbilityDefinition
{
    public string Key { get; set; } = "";

    public string Name { get; set; } = "";

    public string? ClassKey { get; set; }

    public string? SpecializationKey { get; set; }

    public int RequiredLevel { get; set; }

    public decimal CooldownSeconds { get; set; }

    // Only hardcasts can defer their personal cooldown. Instant actions still
    // reserve a charge immediately, including duplicate decisions on one tick.
    public bool CooldownOnCastCompletion { get; set; }

    public decimal GlobalCooldownSeconds { get; set; } = 1.5m;

    public decimal CastTimeSeconds { get; set; }

    public decimal ChannelDurationSeconds { get; set; }

    public decimal ChannelTickIntervalSeconds { get; set; }
    // Opt-in for Forever channels with an immediate application followed by
    // regular ticks (e.g. Penance at 0, 1 and 2 seconds). Existing channels
    // retain their historical interval-only tick schedule.
    public bool ChannelTickAtStart { get; set; }

    public bool IsChanneled =>
        ChannelDurationSeconds > 0m;

    public bool IsOffGlobalCooldown { get; set; }

    // Independent shared cooldown category (for example Warrior stances).
    // Distinct from the ability GCD; other spells may be used during it.
    public string? SharedCooldownGroupKey { get; set; }
    public decimal SharedCooldownSeconds { get; set; }


    // Passive proc abilities are valid sources of aura ticks but must never
    // be directly cast by a player or rotation executor.
    public bool IsPassive { get; set; }

    public int MaxCharges { get; set; } = 1;

    public decimal? ChargeRecoverySeconds { get; set; }

    public List<AbilityResourceCost> ResourceCosts { get; set; } = [];

    // Optional source-side aura requirements evaluated when an ability starts.
    // This is useful for state-gated abilities such as Whirlwind requiring
    // Berserker Stance, while remaining generic for future form/buff gates.
    public List<string> RequiredSourceAuraKeys { get; set; } = [];

    // Prevent meaningless actions such as re-entering the current stance.
    public List<string> ForbiddenSourceAuraKeys { get; set; } = [];

    // Optional OR-style source aura requirements. Empty means unrestricted.
    // Useful for alternative combat windows such as Stealth OR Cutthroat.
    public List<string> RequiredAnySourceAuraKeys { get; set; } = [];

    // Target-side aura gate for generic shield/debuff restrictions.
    public List<string> ForbiddenTargetAuraKeys { get; set; } = [];

    // OR gate for target-owned buffs such as Swiftmend requiring the caster's
    // Rejuvenation or Regrowth. Ownership may be refined by encounter rules.
    public List<string> RequiredAnyTargetAuraKeys { get; set; } = [];

    // Optional execution gate for finisher-style abilities. When set, the
    // target must be at or below this percentage of maximum health when the
    // action starts. Null means no health-threshold restriction.
    public decimal? MaximumTargetHealthPercent { get; set; }

    // Optional source-owned, target-specific reaction window (e.g. Overpower).
    // Opportunities are granted by a combat-event processor, and spent only
    // on successfully completed casts; unrelated targets cannot share them.
    public string? RequiredTargetOpportunityKey { get; set; }

    // Resource consumed after ordinary costs are paid at cast completion.
    // This supports abilities such as Execute that spend a fixed base cost,
    // then convert some or all remaining resource into additional effect.
    public List<AbilityAdditionalResourceConsumption>
        AdditionalResourceConsumptions { get; set; } = [];

    // Cast-time abilities such as Forever Slam can temporarily interrupt one
    // or more background weapon-swing streams. Matching active auto-attacks
    // are suspended when the cast starts and restart with a fresh full swing
    // interval when the cast completes or is cancelled. Empty preserves the
    // existing swing timers.
    public List<string> DelayedAutoAttackWeaponHandKeys { get; set; } = [];

    public List<AbilityEffectDefinition> Effects { get; set; } = [];

    public List<string> Tags { get; set; } = [];

    public GameDataRecordMetadata Metadata { get; set; } = new();
}