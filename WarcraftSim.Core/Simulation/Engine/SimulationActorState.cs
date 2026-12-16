using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Stats;

namespace WarcraftSim.Core.Simulation.Engine;

public sealed class SimulationActorState
{
    public string Key { get; set; } = "";

    public string Name { get; set; } = "";

    public string TeamKey { get; set; } = "";

    // Optional per-actor raid/simulation role. This is deliberately
    // separate from class/spec so any class can be assigned any role.
    public SimulationType? AssignedRole { get; set; }

    public int Level { get; set; } = 1;

    public decimal MaximumHealth { get; set; }

    public decimal CurrentHealth { get; private set; }

    public StatCollection Stats { get; set; } = new();

    public Dictionary<string, ResourceState> Resources { get; } =
        new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, AbilityState> Abilities { get; } =
        new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, AutoAttackState> AutoAttacks { get; } =
        new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, NextSwingReplacementDefinition>
        NextSwingReplacements { get; } =
            new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, DamageTakenResourceGenerationDefinition>
        DamageTakenResourceGenerations { get; } =
            new(StringComparer.OrdinalIgnoreCase);

    public List<AuraInstance> ActiveAuras { get; } = [];

    // Windows are keyed by opportunity and target, never by a global
    // "Overpower ready" boolean. The expiration is exclusive.
    private readonly Dictionary<(string Opportunity, string Target), decimal>
        _reactiveOpportunities = new();

    public List<ReactiveAbilityOpportunityDefinition> ReactiveOpportunityDefinitions { get; } = [];

    public void AddReactiveOpportunityDefinition(ReactiveAbilityOpportunityDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (string.IsNullOrWhiteSpace(definition.OpportunityKey) ||
            string.IsNullOrWhiteSpace(definition.AbilityKey) ||
            definition.DodgeWindowSeconds <= 0m ||
            definition.ProcChancePercent is < 0m or > 100m ||
            definition.ProcChancePercent > 0m && (
                definition.ProcWindowSeconds <= 0m ||
                string.IsNullOrWhiteSpace(definition.RequiredTargetAuraKey) ||
                definition.EligibleResolutionTypes.Count == 0))
        {
            throw new ArgumentException("Invalid reactive opportunity definition.", nameof(definition));
        }
        if (ReactiveOpportunityDefinitions.Any(existing =>
            string.Equals(existing.OpportunityKey, definition.OpportunityKey,
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"Duplicate opportunity '{definition.OpportunityKey}'.");
        }
        ReactiveOpportunityDefinitions.Add(definition);
    }

    public void GrantReactiveOpportunity(string opportunityKey, string targetKey,
        decimal currentTimeSeconds, decimal durationSeconds)
    {
        if (string.IsNullOrWhiteSpace(opportunityKey) ||
            string.IsNullOrWhiteSpace(targetKey) || durationSeconds <= 0m)
        {
            throw new ArgumentException("An opportunity requires keys and a positive duration.");
        }
        var key = (opportunityKey.ToLowerInvariant(), targetKey.ToLowerInvariant());
        var newExpiration = currentTimeSeconds + durationSeconds;
        // A shorter newly-triggered dodge must not truncate an existing,
        // longer Bloodthrill window against the same target.
        _reactiveOpportunities[key] = _reactiveOpportunities.TryGetValue(key,
            out var oldExpiration) ? Math.Max(oldExpiration, newExpiration) : newExpiration;
    }

    public bool HasReactiveOpportunity(string opportunityKey, string targetKey,
        decimal currentTimeSeconds) =>
        _reactiveOpportunities.TryGetValue(
            (opportunityKey.ToLowerInvariant(), targetKey.ToLowerInvariant()), out var expires) &&
        currentTimeSeconds < expires;

    public bool ConsumeReactiveOpportunity(string opportunityKey, string targetKey,
        decimal currentTimeSeconds)
    {
        if (!HasReactiveOpportunity(opportunityKey, targetKey, currentTimeSeconds))
            return false;
        return _reactiveOpportunities.Remove(
            (opportunityKey.ToLowerInvariant(), targetKey.ToLowerInvariant()));
    }

    public Dictionary<string, CriticalStrikeRollingDamageDefinition>
        CriticalStrikeRollingDamageProcs { get; } =
            new(StringComparer.OrdinalIgnoreCase);

    public void AddCriticalStrikeRollingDamageProc(
        CriticalStrikeRollingDamageDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (string.IsNullOrWhiteSpace(definition.Key) ||
            string.IsNullOrWhiteSpace(definition.PeriodicAbility.Key) ||
            string.IsNullOrWhiteSpace(definition.PeriodicEffectKey) ||
            definition.DamageFractionOfWeaponAverage < 0m ||
            definition.EligibleResolutionTypes.Count == 0 ||
            definition.AverageBaseWeaponDamageByHand.Count == 0 ||
            definition.AverageBaseWeaponDamageByHand.Values.Any(value => value < 0m))
        {
            throw new ArgumentException(
                "The critical-strike rolling damage proc configuration is invalid.",
                nameof(definition));
        }

        var effect = definition.PeriodicAbility.Effects.FirstOrDefault(candidate =>
            string.Equals(candidate.Key, definition.PeriodicEffectKey,
                StringComparison.OrdinalIgnoreCase));

        if (effect is null ||
            effect.EffectType != AbilityEffectTypes.PeriodicDamage ||
            !effect.IncludeExpirationBoundaryTick ||
            effect.DurationSeconds is null || effect.DurationSeconds <= 0m ||
            effect.TickIntervalSeconds is null || effect.TickIntervalSeconds <= 0m ||
            PeriodicEffectScheduler.GetScheduledTickCount(
                effect.DurationSeconds.Value, effect.TickIntervalSeconds.Value,
                effect.IncludeExpirationBoundaryTick) == 0 ||
            !definition.PeriodicAbility.IsPassive)
        {
            throw new ArgumentException(
                "A rolling damage proc requires a passive periodic damage ability with ticks.",
                nameof(definition));
        }

        if (CriticalStrikeRollingDamageProcs.ContainsKey(definition.Key))
        {
            throw new InvalidOperationException(
                $"Duplicate critical-strike rolling damage proc '{definition.Key}'.");
        }

        // AddAbility checks the ability key before making any proc visible.
        AddAbility(definition.PeriodicAbility);
        CriticalStrikeRollingDamageProcs.Add(definition.Key, definition);
    }

    public List<AbsorbInstance> ActiveAbsorbs { get; } = [];

    public ThreatTableState ThreatTable { get; } =
        new();

    public ForcedTargetState? ForcedTarget { get; internal set; }

    // Shared cooldowns belong to the actor, not to individual abilities.
    private readonly Dictionary<string, decimal> _sharedCooldowns =
        new(StringComparer.OrdinalIgnoreCase);

    public bool IsSharedCooldownReady(string? groupKey, decimal timeSeconds) =>
        string.IsNullOrWhiteSpace(groupKey) ||
        !_sharedCooldowns.TryGetValue(groupKey, out var readyAt) || timeSeconds >= readyAt;

    public decimal GetSharedCooldownReadyAt(string? groupKey, decimal timeSeconds) =>
        string.IsNullOrWhiteSpace(groupKey) ||
        !_sharedCooldowns.TryGetValue(groupKey, out var readyAt)
            ? timeSeconds : Math.Max(timeSeconds, readyAt);

    public void StartSharedCooldown(string? groupKey, decimal timeSeconds, decimal durationSeconds)
    {
        if (string.IsNullOrWhiteSpace(groupKey) || durationSeconds <= 0m) return;
        var readyAt = timeSeconds + durationSeconds;
        if (_sharedCooldowns.TryGetValue(groupKey, out var existing))
            readyAt = Math.Max(readyAt, existing);
        _sharedCooldowns[groupKey] = readyAt;
    }

    /// <summary>Explicit reset effects may clear one actor-owned shared
    /// cooldown category. No global reset or other actor is affected.</summary>
    public void ResetSharedCooldown(string? groupKey)
    {
        if (!string.IsNullOrWhiteSpace(groupKey))
            _sharedCooldowns.Remove(groupKey);
    }

    public decimal GlobalCooldownReadyAtSeconds { get; private set; }

    public decimal CastReadyAtSeconds { get; private set; }

    public Guid? CurrentCastExecutionId { get; private set; }

    public string? CurrentCastAbilityKey { get; private set; }

    public decimal InitialActionDelaySeconds { get; private set; }

    public decimal InputDelaySeconds { get; private set; }

    public decimal InputReadyAtSeconds { get; private set; }

    // Off-GCD actions bypass the normal GCD portion of the action lock, but
    // must still respect the configured input/latency delay and initial delay.
    public decimal OffGlobalCooldownInputReadyAtSeconds { get; private set; }

    public bool IsAlive =>
        CurrentHealth > 0m;

    public void InitializeHealth(
        decimal maximumHealth,
        decimal? startingHealth = null)
    {
        MaximumHealth =
            Math.Max(
                0m,
                maximumHealth
            );

        CurrentHealth =
            Math.Clamp(
                startingHealth ?? MaximumHealth,
                0m,
                MaximumHealth
            );
    }

    public decimal TakeDamage(
        decimal amount)
    {
        if (amount <= 0m)
        {
            return 0m;
        }

        var actualDamage =
            Math.Min(
                CurrentHealth,
                amount
            );

        CurrentHealth -=
            actualDamage;

        return actualDamage;
    }

    public decimal Heal(
        decimal amount)
    {
        if (amount <= 0m)
        {
            return 0m;
        }

        var previousHealth =
            CurrentHealth;

        CurrentHealth =
            Math.Min(
                MaximumHealth,
                CurrentHealth + amount
            );

        return
            CurrentHealth -
            previousHealth;
    }

    public void AddResource(
        ResourceState resource)
    {
        ArgumentNullException.ThrowIfNull(
            resource
        );

        if (string.IsNullOrWhiteSpace(
                resource.ResourceKey))
        {
            throw new ArgumentException(
                "Simulation resources require a key.",
                nameof(resource)
            );
        }

        if (Resources.ContainsKey(
                resource.ResourceKey))
        {
            throw new InvalidOperationException(
                $"Duplicate simulation resource key '{resource.ResourceKey}' on actor '{Key}'."
            );
        }

        Resources.Add(
            resource.ResourceKey,
            resource
        );
    }

    public void RefreshResources(
        decimal currentTimeSeconds)
    {
        foreach (
            var resource in
            Resources.Values)
        {
            resource.AdvanceTo(
                currentTimeSeconds
            );
        }
    }

    public void AddAbility(
        AbilityDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(
            definition
        );

        if (string.IsNullOrWhiteSpace(
                definition.Key))
        {
            throw new ArgumentException(
                "Simulation abilities require a key.",
                nameof(definition)
            );
        }

        if (Abilities.ContainsKey(
                definition.Key))
        {
            throw new InvalidOperationException(
                $"Duplicate simulation ability key '{definition.Key}' on actor '{Key}'."
            );
        }

        Abilities.Add(
            definition.Key,
            new AbilityState(
                definition
            )
        );
    }

    public void AddDamageTakenResourceGeneration(
        DamageTakenResourceGenerationDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(
            definition
        );

        if (string.IsNullOrWhiteSpace(
                definition.Key))
        {
            throw new ArgumentException(
                "Damage-taken resource generation definitions require a key.",
                nameof(definition)
            );
        }

        if (string.IsNullOrWhiteSpace(
                definition.ResourceKey))
        {
            throw new ArgumentException(
                "Damage-taken resource generation definitions require a resource key.",
                nameof(definition)
            );
        }

        if (definition.ReferenceHealth <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(definition),
                "Damage-taken resource generation requires positive reference health."
            );
        }

        if (definition.ResourcePerReferenceHealthOfEligibleDamage < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(definition),
                "Damage-taken resource generation cannot use a negative coefficient."
            );
        }

        if (
            definition.IgnoredArmorReplacementReductionPercent < 0m ||
            definition.IgnoredArmorReplacementReductionPercent > 100m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(definition),
                "Replacement Armor reduction must be between 0 and 100 percent."
            );
        }

        if (DamageTakenResourceGenerations.ContainsKey(
                definition.Key))
        {
            throw new InvalidOperationException(
                $"Duplicate damage-taken resource generation key '{definition.Key}' on actor '{Key}'."
            );
        }

        DamageTakenResourceGenerations.Add(
            definition.Key,
            definition
        );
    }

    public void AddNextSwingReplacement(
        NextSwingReplacementDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(
            definition
        );

        if (string.IsNullOrWhiteSpace(
                definition.Key))
        {
            throw new ArgumentException(
                "Next-swing replacements require a key.",
                nameof(definition)
            );
        }

        if (NextSwingReplacements.ContainsKey(
                definition.Key))
        {
            throw new InvalidOperationException(
                $"Duplicate next-swing replacement key '{definition.Key}' on actor '{Key}'."
            );
        }

        NextSwingReplacements.Add(
            definition.Key,
            definition
        );
    }

    internal void BeginPreparation(decimal start)
    {
        CastReadyAtSeconds = GlobalCooldownReadyAtSeconds = start;
        InputReadyAtSeconds = OffGlobalCooldownInputReadyAtSeconds = start;
        foreach (var resource in Resources.Values) resource.BeginPreparation(start);
    }

    public void ConfigureActionTiming(
        decimal initialActionDelaySeconds,
        decimal inputDelaySeconds,
        decimal simulationStartSeconds = 0m)
    {
        InitialActionDelaySeconds =
            Math.Max(
                0m,
                initialActionDelaySeconds
            );

        InputDelaySeconds =
            Math.Max(
                0m,
                inputDelaySeconds
            );

        InputReadyAtSeconds =
            Math.Max(
                0m,
                simulationStartSeconds
            ) +
            InitialActionDelaySeconds;
        OffGlobalCooldownInputReadyAtSeconds = InputReadyAtSeconds;
    }

    public bool IsInputReady(
        decimal currentTimeSeconds)
    {
        return
            currentTimeSeconds >=
            InputReadyAtSeconds;
    }

    public bool IsOffGlobalCooldownInputReady(decimal currentTimeSeconds) =>
        currentTimeSeconds >= OffGlobalCooldownInputReadyAtSeconds;

    public void RegisterActionStarted(
        decimal currentTimeSeconds,
        decimal castTimeSeconds,
        decimal globalCooldownSeconds)
    {
        var actionLockSeconds =
            Math.Max(
                Math.Max(
                    0m,
                    castTimeSeconds
                ),
                Math.Max(
                    0m,
                    globalCooldownSeconds
                )
            );

        InputReadyAtSeconds =
            Math.Max(
                InputReadyAtSeconds,
                currentTimeSeconds +
                actionLockSeconds +
                InputDelaySeconds
            );
        OffGlobalCooldownInputReadyAtSeconds = Math.Max(
            OffGlobalCooldownInputReadyAtSeconds,
            currentTimeSeconds + InputDelaySeconds);
    }

    public void TrackCurrentCast(
        Guid executionId,
        string abilityKey,
        decimal castTimeSeconds)
    {
        if (castTimeSeconds <= 0m)
        {
            return;
        }

        CurrentCastExecutionId =
            executionId;

        CurrentCastAbilityKey =
            abilityKey;
    }

    public void CompleteCurrentCast(
        Guid? executionId)
    {
        if (
            !executionId.HasValue ||
            !CurrentCastExecutionId.HasValue ||
            executionId.Value !=
                CurrentCastExecutionId.Value
        )
        {
            return;
        }

        CurrentCastExecutionId =
            null;

        CurrentCastAbilityKey =
            null;
    }

    public Guid? CancelCurrentCast(
        decimal currentTimeSeconds)
    {
        if (!CurrentCastExecutionId.HasValue)
        {
            return null;
        }

        var cancelledExecutionId =
            CurrentCastExecutionId;

        CurrentCastExecutionId =
            null;

        CurrentCastAbilityKey =
            null;

        CastReadyAtSeconds =
            currentTimeSeconds;

        InputReadyAtSeconds = currentTimeSeconds;
        OffGlobalCooldownInputReadyAtSeconds = currentTimeSeconds;

        return
            cancelledExecutionId;
    }

    public bool IsCasting(
        decimal currentTimeSeconds)
    {
        return
            CurrentCastExecutionId.HasValue &&
            currentTimeSeconds <
            CastReadyAtSeconds;
    }

    public void StartGlobalCooldown(
        decimal currentTimeSeconds,
        decimal durationSeconds)
    {
        if (durationSeconds <= 0m)
        {
            return;
        }

        GlobalCooldownReadyAtSeconds =
            Math.Max(
                GlobalCooldownReadyAtSeconds,
                currentTimeSeconds +
                durationSeconds
            );
    }

    public bool IsGlobalCooldownReady(
        decimal currentTimeSeconds)
    {
        return
            currentTimeSeconds >=
            GlobalCooldownReadyAtSeconds;
    }

    public void StartCast(
        decimal currentTimeSeconds,
        decimal castTimeSeconds)
    {
        CastReadyAtSeconds =
            Math.Max(
                CastReadyAtSeconds,
                currentTimeSeconds +
                Math.Max(
                    0m,
                    castTimeSeconds
                )
            );
    }

    public bool IsCastReady(
        decimal currentTimeSeconds)
    {
        return
            currentTimeSeconds >=
            CastReadyAtSeconds;
    }
}
