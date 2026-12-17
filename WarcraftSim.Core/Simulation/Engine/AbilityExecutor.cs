using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Auras;

namespace WarcraftSim.Core.Simulation.Engine;

public sealed class AbilityExecutor : ICombatEventProcessor
{
    private readonly AuraManager _auraManager;
    private readonly Func<IAbilityResourceCostPolicy?>? _resourceCostPolicy;

    private readonly ICombatRollResolver _combatRollResolver;

    private readonly IDamageMitigationResolver _damageMitigationResolver;

    private readonly ForcedTargetManager _forcedTargetManager;

    private readonly AbsorbManager _absorbManager;

    private readonly IAbilityTimingProvider
        _abilityTimingProvider;

    private readonly HashSet<string> _completionOrderedAbilityKeys;

    public AbilityExecutor(
        AuraManager auraManager,
        ICombatRollResolver combatRollResolver,
        IDamageMitigationResolver damageMitigationResolver,
        ForcedTargetManager? forcedTargetManager = null,
        AbsorbManager? absorbManager = null,
        IAbilityTimingProvider? abilityTimingProvider = null,
        IReadOnlySet<string>? completionOrderedAbilityKeys = null,
        Func<IAbilityResourceCostPolicy?>? resourceCostPolicy = null)
    {
        _auraManager = auraManager;
        _resourceCostPolicy = resourceCostPolicy;
        _combatRollResolver = combatRollResolver;
        _damageMitigationResolver = damageMitigationResolver;
        _forcedTargetManager =
            forcedTargetManager ??
            new ForcedTargetManager();

        _absorbManager =
            absorbManager ??
            new AbsorbManager();

        _abilityTimingProvider =
            abilityTimingProvider ??
            BaseAbilityTimingProvider.Instance;
        // Copy caller-owned sets: later mutation cannot change an executor's ordering.
        _completionOrderedAbilityKeys = new(completionOrderedAbilityKeys?.ToArray() ?? Array.Empty<string>(),
            StringComparer.OrdinalIgnoreCase);
    }

    public decimal? GetNextAffordableTime(SimulationContext context, SimulationActorState actor, AbilityDefinition ability)
    {
        var policy = _resourceCostPolicy?.Invoke();
        return policy is null
            ? ResourceAvailabilityCalculator.GetNextAffordableTime(actor, ability, context.CurrentTimeSeconds)
            : policy.GetNextAffordableTime(context, actor, ability);
    }

    public AbilityUseResult TryStartAbility(
        SimulationContext context,
        string sourceActorKey,
        string targetActorKey,
        string abilityKey)
    {
        var source = context.GetActor(sourceActorKey);

        if (source is null)
        {
            return AbilityUseResult.Failed(
                $"Source actor '{sourceActorKey}' was not found."
            );
        }

        if (!source.IsAlive)
        {
            return AbilityUseResult.Failed(
                $"{source.Name} is dead."
            );
        }

        // Off-GCD actions bypass the normal action/GCD lock, not the actor's
        // configured input delay. Otherwise repeated off-GCD casts at the
        // same timestamp incorrectly pass through the ownership gate.
        var offGcdInput = source.Abilities.TryGetValue(abilityKey, out var inputAbility) &&
            inputAbility.Definition.IsOffGlobalCooldown;
        if (offGcdInput
            ? !source.IsOffGlobalCooldownInputReady(context.CurrentTimeSeconds)
            : !source.IsInputReady(context.CurrentTimeSeconds))
        {
            return AbilityUseResult.Failed(
                $"{source.Name} is not ready for another action."
            );
        }

        // Opt-in casts retain ownership until completion dispatch so their
        // resources/procs settle before another action snapshots them. Legacy
        // callers and instant/off-GCD queued actions retain their existing rules.
        var hasPendingCastCompletion = source.CurrentCastExecutionId is Guid liveCastId &&
            context.GetAbilityExecution(liveCastId) is
            { IsCancelled: false, CastCompletionProcessed: false } liveCast &&
            liveCast.SourceActorKey == source.Key && liveCast.Timing.CastTimeSeconds > 0m &&
            (_completionOrderedAbilityKeys.Contains(liveCast.AbilityKey) ||
                source.Abilities[liveCast.AbilityKey].Definition.CooldownOnCastCompletion);
        if (!source.IsCastReady(
                context.CurrentTimeSeconds) || hasPendingCastCompletion)
        {
            return AbilityUseResult.Failed(
                $"{source.Name} is already casting."
            );
        }

        var target = context.GetActor(targetActorKey);

        if (target is null)
        {
            return AbilityUseResult.Failed(
                $"Target actor '{targetActorKey}' was not found."
            );
        }

        if (!target.IsAlive)
        {
            return AbilityUseResult.Failed(
                $"{target.Name} is dead."
            );
        }

        if (!source.Abilities.TryGetValue(
                abilityKey,
                out var abilityState))
        {
            return AbilityUseResult.Failed(
                $"{source.Name} does not have ability '{abilityKey}'."
            );
        }

        var ability = abilityState.Definition;

        if (ability.IsPassive)
        {
            return AbilityUseResult.Failed(
                $"Passive ability '{ability.Key}' cannot be cast directly.");
        }

        foreach (var requiredAuraKey in ability.RequiredSourceAuraKeys)
        {
            var hasRequiredAura =
                source.ActiveAuras.Any(aura =>
                    aura.IsActiveAt(context.CurrentTimeSeconds) &&
                    string.Equals(
                        aura.Definition.Key,
                        requiredAuraKey,
                        StringComparison.OrdinalIgnoreCase
                    ));

            if (!hasRequiredAura)
            {
                return AbilityUseResult.Failed(
                    $"{ability.Name} requires source aura '{requiredAuraKey}'."
                );
            }
        }

        if (ability.RequiredAnySourceAuraKeys.Count > 0 &&
            !ability.RequiredAnySourceAuraKeys.Any(key => source.ActiveAuras.Any(aura =>
                aura.IsActiveAt(context.CurrentTimeSeconds) &&
                string.Equals(aura.Definition.Key, key, StringComparison.OrdinalIgnoreCase))))
            return AbilityUseResult.Failed($"{ability.Name} requires one of the source auras: " +
                string.Join(", ", ability.RequiredAnySourceAuraKeys));

        foreach (var forbiddenAuraKey in ability.ForbiddenSourceAuraKeys)
        {
            if (source.ActiveAuras.Any(aura =>
                aura.IsActiveAt(context.CurrentTimeSeconds) &&
                string.Equals(aura.Definition.Key, forbiddenAuraKey,
                    StringComparison.OrdinalIgnoreCase)))
            {
                return AbilityUseResult.Failed(
                    $"{ability.Name} cannot be used while aura '{forbiddenAuraKey}' is active.");
            }
        }

        foreach (var forbiddenTargetAuraKey in ability.ForbiddenTargetAuraKeys)
        {
            if (target.ActiveAuras.Any(aura =>
                aura.IsActiveAt(context.CurrentTimeSeconds) &&
                string.Equals(aura.Definition.Key, forbiddenTargetAuraKey,
                    StringComparison.OrdinalIgnoreCase)))
                return AbilityUseResult.Failed(
                    $"{ability.Name} cannot be used while target has '{forbiddenTargetAuraKey}'.");
        }

        if (ability.RequiredAnyTargetAuraKeys.Count > 0 &&
            !ability.RequiredAnyTargetAuraKeys.Any(key => target.ActiveAuras.Any(aura =>
                aura.IsActiveAt(context.CurrentTimeSeconds) &&
                string.Equals(aura.Definition.Key, key, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(aura.SourceActorKey, source.Key, StringComparison.OrdinalIgnoreCase))))
            return AbilityUseResult.Failed($"{ability.Name} requires one of the caster's target auras: " +
                string.Join(", ", ability.RequiredAnyTargetAuraKeys));

        if (ability.MaximumTargetHealthPercent.HasValue)
        {
            var allowedPercent = ability.MaximumTargetHealthPercent.Value;

            if (target.MaximumHealth <= 0m ||
                context.GetHealthPercentForConditions(target) > allowedPercent)
            {
                return AbilityUseResult.Failed(
                    $"{ability.Name} requires the target to be at or below {allowedPercent:0.##}% health."
                );
            }
        }

        if (!string.IsNullOrWhiteSpace(ability.RequiredTargetOpportunityKey) &&
            !source.HasReactiveOpportunity(ability.RequiredTargetOpportunityKey,
                target.Key, context.CurrentTimeSeconds))
        {
            return AbilityUseResult.Failed(
                $"{ability.Name} requires an active opportunity against {target.Name}.");
        }

        if (!abilityState.IsReady(
                context.CurrentTimeSeconds))
        {
            return AbilityUseResult.Failed(
                $"{ability.Name} is on cooldown."
            );
        }

        if (!source.IsSharedCooldownReady(ability.SharedCooldownGroupKey,
                context.CurrentTimeSeconds))
            return AbilityUseResult.Failed($"Shared cooldown '{ability.SharedCooldownGroupKey}' is active.");

        if (
            !ability.IsOffGlobalCooldown &&
            !source.IsGlobalCooldownReady(
                context.CurrentTimeSeconds)
        )
        {
            return AbilityUseResult.Failed(
                "Global cooldown is active."
            );
        }

        _resourceCostPolicy?.Invoke()?.Synchronize(context, source, ability);
        var combinedCosts=ResourceAvailabilityCalculator.ResolveCombinedCosts(
            source,ability.ResourceCosts);
        if(combinedCosts is null)
            return AbilityUseResult.Failed("Required resource is missing.");
        foreach(var (resourceKey,cost) in combinedCosts)
            if(!source.Resources[resourceKey].CanSpend(cost))
                return AbilityUseResult.Failed($"Not enough {resourceKey}.");

        foreach (var additionalConsumption in ability.AdditionalResourceConsumptions)
        {
            if (!source.Resources.ContainsKey(
                    additionalConsumption.ResourceKey))
            {
                return AbilityUseResult.Failed(
                    $"Additional resource '{additionalConsumption.ResourceKey}' was not found."
                );
            }
        }

        var timing =
            _abilityTimingProvider.Resolve(
                context,
                source,
                ability
            );

        var execution =
            new AbilityExecutionState
            {
                SourceActorKey = sourceActorKey,
                TargetActorKey = targetActorKey,
                AbilityKey = ability.Key,
                Timing = timing
            };

        execution.InitializeCastCompletion(
            context.CurrentTimeSeconds + Math.Max(0m, timing.CastTimeSeconds));

        context.AddAbilityExecution(
            execution
        );

        if (!ability.CooldownOnCastCompletion || timing.CastTimeSeconds <= 0m)
            abilityState.ConsumeCharge(context.CurrentTimeSeconds);
        source.StartSharedCooldown(ability.SharedCooldownGroupKey,
            context.CurrentTimeSeconds, ability.SharedCooldownSeconds);

        if (!ability.IsOffGlobalCooldown)
        {
            source.StartGlobalCooldown(
                context.CurrentTimeSeconds,
                timing.GlobalCooldownSeconds
            );
        }

        var totalActionDurationSeconds =
            Math.Max(
                0m,
                timing.CastTimeSeconds
            ) +
            Math.Max(
                0m,
                timing.ChannelDurationSeconds
            );

        source.StartCast(
            context.CurrentTimeSeconds,
            totalActionDurationSeconds
        );

        source.TrackCurrentCast(
            execution.Id,
            ability.Key,
            totalActionDurationSeconds
        );

        source.RegisterActionStarted(
            context.CurrentTimeSeconds,
            totalActionDurationSeconds,
            ability.IsOffGlobalCooldown
                ? 0m
                : timing.GlobalCooldownSeconds
        );
        // An instant off-GCD state transition still resolves via a queued
        // AbilityCastCompleted event. Prevent a normal GCD ability from
        // observing the old aura within the same event dispatch; this tiny
        // event-ordering barrier is NOT the stance cooldown or an ability GCD.
        if (ability.IsOffGlobalCooldown &&
            !string.IsNullOrWhiteSpace(ability.SharedCooldownGroupKey) &&
            totalActionDurationSeconds == 0m)
            source.RegisterActionStarted(context.CurrentTimeSeconds, 0.000001m, 0m);

        context.EmitEvent(
            new CombatEvent
            {
                TimeSeconds =
                    context.CurrentTimeSeconds,

                Type =
                    CombatEventType.AbilityCastStarted,

                SourceActorKey =
                    sourceActorKey,

                TargetActorKey =
                    targetActorKey,

                AbilityKey =
                    ability.Key,

                AbilityExecutionId =
                    execution.Id,

                Description =
                    $"{source.Name} started casting {ability.Name}."
            }
        );

        context.ScheduleEvent(
            new CombatEvent
            {
                TimeSeconds =
                    context.CurrentTimeSeconds +
                    Math.Max(
                        0m,
                        timing.CastTimeSeconds
                    ),

                Type =
                    CombatEventType.AbilityCastCompleted,

                SourceActorKey =
                    sourceActorKey,

                TargetActorKey =
                    targetActorKey,

                AbilityKey =
                    ability.Key,

                AbilityExecutionId =
                    execution.Id,

                Description =
                    $"{source.Name} completed {ability.Name}."
            }
        );

        return AbilityUseResult.Succeeded();
    }

    /// <summary>
    /// Resolves triggered direct damage through the normal combat roll, damage,
    /// mitigation, and event pipeline without initiating a player ability cast.
    /// Available to event processors in other assemblies (for example, class
    /// talent extra attacks). No GCD or resource cost is applied by this method.
    /// </summary>
    public CombatRollResult ExecuteBackgroundDirectDamage(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        string abilityKey,
        string abilityName,
        AbilityEffectDefinition damageEffect,
        decimal damageValueMultiplier = 1m,
        CombatEffectDeliveryType deliveryType = CombatEffectDeliveryType.Direct)
    {
        ArgumentNullException.ThrowIfNull(
            context
        );

        ArgumentNullException.ThrowIfNull(
            source
        );

        ArgumentNullException.ThrowIfNull(
            target
        );

        ArgumentNullException.ThrowIfNull(
            damageEffect
        );

        if (damageValueMultiplier < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(damageValueMultiplier),
                damageValueMultiplier,
                "Background damage multipliers cannot be negative."
            );
        }

        if (!string.Equals(
                damageEffect.EffectType,
                AbilityEffectTypes.DirectDamage,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "Background damage execution requires a direct-damage effect.",
                nameof(damageEffect)
            );
        }

        var ability =
            new AbilityDefinition
            {
                Key =
                    abilityKey,

                Name =
                    abilityName,

                IsOffGlobalCooldown =
                    true,

                Effects =
                    [
                        damageEffect
                    ]
            };

        return ApplyDamage(
            context,
            source,
            target,
            ability,
            damageEffect,
            abilityExecutionId: null,
            deliveryType:
                deliveryType,
            damageValueMultiplier:
                damageValueMultiplier
        );
    }

    /// <summary>
    /// Extend a live hard-cast after taking damage. The context postpones
    /// any already-queued completion; this method extends actor input locks.
    /// Channel ticks are intentionally not moved by hard-cast pushback.
    /// </summary>
    public decimal TryPushbackCurrentCast(SimulationContext context,
        string sourceActorKey, decimal seconds, decimal maximumTotalSeconds = 1m)
    {
        ArgumentNullException.ThrowIfNull(context);
        var source = context.GetActor(sourceActorKey);
        if (source?.CurrentCastExecutionId is not Guid executionId)
            return 0m;
        var execution = context.GetAbilityExecution(executionId);
        if (execution is null || execution.IsCancelled || execution.IsChanneling ||
            execution.Timing.CastTimeSeconds <= 0m ||
            execution.CastCompletionDueAtSeconds <= context.CurrentTimeSeconds)
            return 0m;
        var actual = execution.ApplyCastPushback(seconds, maximumTotalSeconds);
        if (actual > 0m)
        {
            var remaining = execution.CastCompletionDueAtSeconds - context.CurrentTimeSeconds;
            source.StartCast(context.CurrentTimeSeconds, remaining);
            source.RegisterActionStarted(context.CurrentTimeSeconds, remaining, 0m);
        }
        return actual;
    }

    public bool TryCancelCurrentCast(
        SimulationContext context,
        string sourceActorKey)
    {
        ArgumentNullException.ThrowIfNull(
            context
        );

        var source =
            context.GetActor(
                sourceActorKey
            );

        if (
            source is null ||
            !source.CurrentCastExecutionId.HasValue
        )
        {
            return false;
        }

        var executionId =
            source.CurrentCastExecutionId.Value;

        var abilityKey =
            source.CurrentCastAbilityKey;

        var execution =
            context.GetAbilityExecution(
                executionId
            );

        var wasChanneling =
            execution?.IsChanneling ==
            true;

        var cancelledExecutionId =
            source.CancelCurrentCast(
                context.CurrentTimeSeconds
            );

        if (!cancelledExecutionId.HasValue)
        {
            return false;
        }

        context.CancelAbilityExecution(
            cancelledExecutionId.Value,
            context.CurrentTimeSeconds
        );

        context.EmitEvent(
            new CombatEvent
            {
                TimeSeconds =
                    context.CurrentTimeSeconds,

                Type =
                    wasChanneling
                        ? CombatEventType.AbilityChannelCancelled
                        : CombatEventType.AbilityCastCancelled,

                SourceActorKey =
                    source.Key,

                TargetActorKey =
                    execution?.TargetActorKey,

                AbilityKey =
                    abilityKey,

                AbilityExecutionId =
                    cancelledExecutionId,

                Description =
                    wasChanneling
                        ? $"{source.Name} cancelled channeling {abilityKey}."
                        : $"{source.Name} cancelled {abilityKey}."
            }
        );

        return true;
    }

    public void Process(
        SimulationContext context,
        CombatEvent combatEvent)
    {
        switch (combatEvent.Type)
        {
            case CombatEventType.AbilityCastCompleted:
                ProcessAbilityCompletion(
                    context,
                    combatEvent
                );
                break;

            case CombatEventType.AbilityEffectImpact:
                ProcessAbilityEffectImpact(
                    context,
                    combatEvent
                );
                break;

            case CombatEventType.PeriodicTick:
                ProcessPeriodicTick(
                    context,
                    combatEvent
                );
                break;

            case CombatEventType.ForcedTargetExpiration:
                _forcedTargetManager.Process(
                    context,
                    combatEvent
                );
                break;

            case CombatEventType.AbsorbExpiration:
                _absorbManager.Process(
                    context,
                    combatEvent
                );
                break;

            case CombatEventType.AbilityChannelTick:
                ProcessAbilityChannelTick(
                    context,
                    combatEvent
                );
                break;

            case CombatEventType.AbilityChannelCompleted:
                if (combatEvent.IsInternal)
                {
                    ProcessAbilityChannelCompletion(
                        context,
                        combatEvent
                    );
                }
                break;
        }
    }

    private void ProcessAbilityCompletion(
        SimulationContext context,
        CombatEvent combatEvent)
    {
        var source =
            GetSourceActor(
                context,
                combatEvent
            );

        var target =
            GetTargetActor(
                context,
                combatEvent
            );

        if (
            source is null ||
            target is null ||
            !source.IsAlive ||
            !target.IsAlive ||
            string.IsNullOrWhiteSpace(
                combatEvent.AbilityKey) ||
            !combatEvent.AbilityExecutionId.HasValue
        )
        {
            return;
        }

        if (!source.Abilities.TryGetValue(
                combatEvent.AbilityKey,
                out var abilityState))
        {
            return;
        }

        var ability =
            abilityState.Definition;

        var execution =
            context.GetAbilityExecution(
                combatEvent.AbilityExecutionId.Value
            );

        if (
            execution is null ||
            !execution.TryClaimCastCompletion())
        {
            return;
        }

        if (!ability.IsChanneled)
        {
            source.CompleteCurrentCast(
                combatEvent.AbilityExecutionId
            );
        }

        if (!TrySpendResourceCosts(
                context,
                source,
                ability))
        {
            if (ability.IsChanneled)
            {
                source.CancelCurrentCast(
                    context.CurrentTimeSeconds
                );

                context.CancelAbilityExecution(
                    combatEvent.AbilityExecutionId.Value,
                    context.CurrentTimeSeconds
                );
            }

            return;
        }

        if (ability.CooldownOnCastCompletion && execution.Timing.CastTimeSeconds > 0m)
            abilityState.ConsumeCharge(context.CurrentTimeSeconds);

        // Successful completion owns the opportunity. An interrupted or
        // unaffordable cast must never consume it.
        if (!string.IsNullOrWhiteSpace(ability.RequiredTargetOpportunityKey))
        {
            source.ConsumeReactiveOpportunity(ability.RequiredTargetOpportunityKey,
                target.Key, context.CurrentTimeSeconds);
        }

        ConsumeAdditionalResources(
            context,
            source,
            ability,
            execution
        );

        if (ability.IsChanneled)
        {
            StartChannel(
                context,
                source,
                target,
                ability,
                execution
            );
        }

        var orderedEffects =
            OrderEffectsByDependencies(
                ability.Effects
            );

        var effectLookup =
            ability.Effects
                .Where(effect =>
                    !string.IsNullOrWhiteSpace(
                        effect.Key))
                .ToDictionary(
                    effect => effect.Key,
                    StringComparer.OrdinalIgnoreCase
                );

        foreach (var effect in orderedEffects)
        {
            if (
                ability.IsChanneled &&
                effect.ApplyOnChannelTick)
            {
                continue;
            }

            var effectTargets =
                EffectTargetResolver.Resolve(
                    context,
                    source,
                    target,
                    effect
                );

            if (effectTargets.Count == 0)
            {
                continue;
            }

            var travelTime =
                GetEffectiveTravelTime(
                    effect,
                    effectLookup,
                    []
                );

            foreach (
                var effectTarget in
                effectTargets)
            {
                if (travelTime <= 0m)
                {
                    ApplyEffect(
                        context,
                        source,
                        effectTarget,
                        ability,
                        effect,
                        combatEvent.AbilityExecutionId.Value
                    );

                    continue;
                }

                ScheduleImpact(context, source, effectTarget, ability, effect, execution.Id,
                    travelTime, CombatEffectDeliveryType.Direct);
            }
        }
    }

    private static void ScheduleImpact(SimulationContext context, SimulationActorState source,
        SimulationActorState target, AbilityDefinition ability, AbilityEffectDefinition effect,
        Guid executionId, decimal delay, CombatEffectDeliveryType delivery)
    {
        context.ScheduleEvent(new CombatEvent
        {
            TimeSeconds = context.CurrentTimeSeconds + delay,
            Type = CombatEventType.AbilityEffectImpact,
            SourceActorKey = source.Key,
            TargetActorKey = target.Key,
            AbilityKey = ability.Key,
            AbilityExecutionId = executionId,
            EffectKey = effect.Key,
            SchoolKey = effect.SchoolKey,
            EffectDeliveryType = delivery,
            LaunchedEffect = effect.SnapshotAtLaunch ? effect.AtLaunch(source.Stats) : null,
            IsInternal = true,
            Description = $"{ability.Name} effect {effect.Key} is traveling to {target.Name}."
        });
    }

    private void StartChannel(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        AbilityDefinition ability,
        AbilityExecutionState execution)
    {
        execution.StartChannel(
            context.CurrentTimeSeconds,
            execution.Timing.ChannelDurationSeconds
        );

        context.EmitEvent(
            new CombatEvent
            {
                TimeSeconds =
                    context.CurrentTimeSeconds,

                Type =
                    CombatEventType.AbilityChannelStarted,

                SourceActorKey =
                    source.Key,

                TargetActorKey =
                    target.Key,

                AbilityKey =
                    ability.Key,

                AbilityExecutionId =
                    execution.Id,

                Description =
                    $"{source.Name} started channeling {ability.Name}."
            }
        );

        var tickCount =
            (int)Math.Floor(
                execution.Timing.ChannelDurationSeconds /
                execution.Timing.ChannelTickIntervalSeconds
            );

        for (
            var tickNumber = ability.ChannelTickAtStart ? 0 : 1;
            tickNumber <= tickCount;
            tickNumber++)
        {
            context.ScheduleEvent(
                new CombatEvent
                {
                    TimeSeconds =
                        context.CurrentTimeSeconds +
                        execution.Timing.ChannelTickIntervalSeconds *
                        tickNumber,

                    Type =
                        CombatEventType.AbilityChannelTick,

                    SourceActorKey =
                        source.Key,

                    TargetActorKey =
                        target.Key,

                    AbilityKey =
                        ability.Key,

                    AbilityExecutionId =
                        execution.Id,

                    EffectDeliveryType =
                        CombatEffectDeliveryType.ChannelTick,

                    IsInternal =
                        true,

                    Description =
                        $"{ability.Name} channel tick {tickNumber}."
                }
            );
        }

        context.ScheduleEvent(
            new CombatEvent
            {
                TimeSeconds =
                    context.CurrentTimeSeconds +
                    execution.Timing.ChannelDurationSeconds,

                Type =
                    CombatEventType.AbilityChannelCompleted,

                SourceActorKey =
                    source.Key,

                TargetActorKey =
                    target.Key,

                AbilityKey =
                    ability.Key,

                AbilityExecutionId =
                    execution.Id,

                IsInternal =
                    true,

                Description =
                    $"{ability.Name} channel completion check."
            }
        );
    }

    private void ProcessAbilityChannelTick(
        SimulationContext context,
        CombatEvent combatEvent)
    {
        if (
            !combatEvent.AbilityExecutionId.HasValue ||
            string.IsNullOrWhiteSpace(
                combatEvent.AbilityKey))
        {
            return;
        }

        var execution =
            context.GetAbilityExecution(
                combatEvent.AbilityExecutionId.Value
            );

        if (
            execution is null ||
            execution.IsCancelled ||
            !execution.IsChanneling)
        {
            return;
        }

        var source =
            context.GetActor(
                execution.SourceActorKey
            );

        var primaryTarget =
            context.GetActor(
                execution.TargetActorKey
            );

        if (
            source is null ||
            primaryTarget is null ||
            !source.IsAlive ||
            !source.Abilities.TryGetValue(
                combatEvent.AbilityKey,
                out var abilityState))
        {
            return;
        }

        var ability =
            abilityState.Definition;

        var channelEffects =
            OrderEffectsByDependencies(
                ability.Effects
                    .Where(
                        effect =>
                            effect.ApplyOnChannelTick
                    )
                    .ToList()
            );

        foreach (
            var effect in
            channelEffects)
        {
            var effectTargets =
                EffectTargetResolver.Resolve(
                    context,
                    source,
                    primaryTarget,
                    effect
                );

            foreach (
                var effectTarget in
                effectTargets)
            {
                if (effect.TravelTimeSeconds > 0m)
                {
                    ScheduleImpact(context, source, effectTarget, ability, effect, execution.Id,
                        effect.TravelTimeSeconds, CombatEffectDeliveryType.ChannelTick);
                    continue;
                }
                ApplyChannelTickEffect(
                    context,
                    source,
                    effectTarget,
                    ability,
                    effect,
                    execution.Id
                );
            }
        }
    }

    private void ApplyChannelTickEffect(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        AbilityDefinition ability,
        AbilityEffectDefinition effect,
        Guid abilityExecutionId)
    {
        if (!IsDependencySatisfied(
                context,
                abilityExecutionId,
                effect,
                target.Key))
        {
            return;
        }

        switch (effect.EffectType)
        {
            case AbilityEffectTypes.DirectDamage:
                ApplyDamage(
                    context,
                    source,
                    target,
                    ability,
                    effect,
                    abilityExecutionId,
                    deliveryType:
                        CombatEffectDeliveryType.ChannelTick
                );
                break;

            case AbilityEffectTypes.DirectHealing:
                ApplyHealing(
                    context,
                    source,
                    target,
                    ability,
                    effect,
                    abilityExecutionId,
                    deliveryType:
                        CombatEffectDeliveryType.ChannelTick
                );
                break;

            default:
                ApplyEffect(
                    context,
                    source,
                    target,
                    ability,
                    effect,
                    abilityExecutionId
                );
                break;
        }
    }

    private void ProcessAbilityChannelCompletion(
        SimulationContext context,
        CombatEvent combatEvent)
    {
        if (!combatEvent.AbilityExecutionId.HasValue)
        {
            return;
        }

        var execution =
            context.GetAbilityExecution(
                combatEvent.AbilityExecutionId.Value
            );

        if (
            execution is null ||
            execution.IsCancelled ||
            !execution.IsChanneling)
        {
            return;
        }

        var source =
            context.GetActor(
                execution.SourceActorKey
            );

        if (source is null)
        {
            return;
        }

        source.CompleteCurrentCast(
            execution.Id
        );

        execution.CompleteChannel(
            context.CurrentTimeSeconds
        );

        context.EmitEvent(
            new CombatEvent
            {
                TimeSeconds =
                    context.CurrentTimeSeconds,

                Type =
                    CombatEventType.AbilityChannelCompleted,

                SourceActorKey =
                    execution.SourceActorKey,

                TargetActorKey =
                    execution.TargetActorKey,

                AbilityKey =
                    execution.AbilityKey,

                AbilityExecutionId =
                    execution.Id,

                Description =
                    $"{source.Name} completed channeling {execution.AbilityKey}."
            }
        );
    }

    private void ProcessAbilityEffectImpact(
        SimulationContext context,
        CombatEvent combatEvent)
    {
        var source =
            GetSourceActor(
                context,
                combatEvent
            );

        var target =
            GetTargetActor(
                context,
                combatEvent
            );

        if (
            source is null ||
            target is null ||
            !source.IsAlive ||
            !target.IsAlive ||
            string.IsNullOrWhiteSpace(
                combatEvent.AbilityKey) ||
            string.IsNullOrWhiteSpace(
                combatEvent.EffectKey) ||
            !combatEvent.AbilityExecutionId.HasValue
        )
        {
            return;
        }

        if (!source.Abilities.TryGetValue(
                combatEvent.AbilityKey,
                out var abilityState))
        {
            return;
        }

        var effect = combatEvent.LaunchedEffect ??
            abilityState.Definition.Effects
                .FirstOrDefault(candidate =>
                    string.Equals(
                        candidate.Key,
                        combatEvent.EffectKey,
                        StringComparison.OrdinalIgnoreCase
                    )
                );

        if (effect is null)
        {
            return;
        }

        if (combatEvent.IsChannelTick)
        {
            // A launched missile survives the end or cancellation of its channel.
            ApplyChannelTickEffect(context, source, target, abilityState.Definition,
                effect, combatEvent.AbilityExecutionId.Value);
            return;
        }

        ApplyEffect(
            context,
            source,
            target,
            abilityState.Definition,
            effect,
            combatEvent.AbilityExecutionId.Value
        );
    }

    private void ApplyEffect(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        AbilityDefinition ability,
        AbilityEffectDefinition effect,
        Guid abilityExecutionId)
    {
        if (!IsDependencySatisfied(
                context,
                abilityExecutionId,
                effect,
                target.Key))
        {
            return;
        }

        switch (effect.EffectType)
        {
            case AbilityEffectTypes.DirectDamage:
                ApplyDamage(
                    context,
                    source,
                    target,
                    ability,
                    effect,
                    abilityExecutionId,
                    deliveryType:
                        CombatEffectDeliveryType.Direct
                );
                break;

            case AbilityEffectTypes.DirectHealing:
                ApplyHealing(
                    context,
                    source,
                    target,
                    ability,
                    effect,
                    abilityExecutionId,
                    deliveryType:
                        CombatEffectDeliveryType.Direct
                );
                break;

            case AbilityEffectTypes.PeriodicDamage:
            case AbilityEffectTypes.PeriodicHealing:
            case AbilityEffectTypes.PeriodicResourceChange:
                var periodicApplication=ApplyPeriodicEffect(
                    context,
                    source,
                    target,
                    ability,
                    effect,
                    abilityExecutionId
                );

                context.RecordAbilityEffectResult(
            abilityExecutionId, effect.Key, periodicApplication, target.Key
        );
                break;

            case AbilityEffectTypes.Threat:
                ApplyThreat(
                    context,
                    source,
                    target,
                    ability,
                    effect,
                    abilityExecutionId
                );
                break;

            case AbilityEffectTypes.Taunt:
                ApplyTaunt(
                    context,
                    source,
                    target,
                    ability,
                    effect,
                    abilityExecutionId
                );
                break;

            case AbilityEffectTypes.ApplyAura:
                ApplyExplicitAura(
                    context,
                    source,
                    target,
                    ability,
                    effect,
                    abilityExecutionId
                );
                break;

            case AbilityEffectTypes.RemoveAura:
                ApplyExplicitAuraRemoval(
                    context,
                    source,
                    target,
                    ability,
                    effect,
                    abilityExecutionId
                );
                break;

            case AbilityEffectTypes.ResourceChange:
                ApplyResourceChange(
                    context,
                    source,
                    target,
                    ability,
                    effect,
                    abilityExecutionId
                );
                break;

            case AbilityEffectTypes.HealthChange:
                ApplyHealthChange(
                    context,
                    source,
                    target,
                    ability,
                    effect,
                    abilityExecutionId
                );
                break;

            case AbilityEffectTypes.Absorb:
                ApplyAbsorb(
                    context,
                    source,
                    target,
                    ability,
                    effect,
                    abilityExecutionId
                );
                break;
        }
    }

    private void ApplyHealthChange(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        AbilityDefinition ability,
        AbilityEffectDefinition effect,
        Guid abilityExecutionId)
    {
        var amount =
            RollEffectValue(
                context,
                source,
                effect
            );

        var targetWasAlive =
            target.IsAlive;

        decimal actualChange;

        if (string.Equals(
                effect.HealthChangeOperation,
                HealthChangeOperationTypes.Damage,
                StringComparison.OrdinalIgnoreCase))
        {
            actualChange =
                -target.TakeDamage(amount);
        }
        else if (string.Equals(
                     effect.HealthChangeOperation,
                     HealthChangeOperationTypes.Heal,
                     StringComparison.OrdinalIgnoreCase))
        {
            actualChange =
                target.Heal(amount);
        }
        else
        {
            throw new InvalidOperationException(
                $"Unknown health change operation '{effect.HealthChangeOperation}'."
            );
        }

        context.RecordAbilityEffectResult(
            abilityExecutionId, effect.Key, CombatRollResult.Hit(), target.Key
        );

        if (actualChange != 0m)
        {
            context.EmitEvent(
                new CombatEvent
                {
                    TimeSeconds =
                        context.CurrentTimeSeconds,

                    Type =
                        CombatEventType.HealthChanged,

                    SourceActorKey =
                        source.Key,

                    TargetActorKey =
                        target.Key,

                    AbilityKey =
                        ability.Key,

                    AbilityExecutionId =
                        abilityExecutionId,

                    EffectKey =
                        effect.Key,

                    Amount =
                        actualChange,

                    Description =
                        $"{ability.Name} changed {target.Name}'s health by {actualChange:0.##}."
                }
            );
        }

        if (
            targetWasAlive &&
            !target.IsAlive)
        {
            context.EmitEvent(
                new CombatEvent
                {
                    TimeSeconds = context.CurrentTimeSeconds,
                    Type = CombatEventType.ActorDied,
                    SourceActorKey = source.Key,
                    TargetActorKey = target.Key,
                    AbilityKey = ability.Key,
                    AbilityExecutionId = abilityExecutionId,
                    EffectKey = effect.Key,
                    Description = $"{target.Name} died."
                }
            );
        }
    }

    private void ApplyAbsorb(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        AbilityDefinition ability,
        AbilityEffectDefinition effect,
        Guid abilityExecutionId)
    {
        var roll =
            _combatRollResolver.Resolve(
                context,
                source,
                target,
                ability,
                effect
            );

        context.RecordAbilityEffectResult(
            abilityExecutionId, effect.Key, roll, target.Key
        );

        if (!roll.Landed)
        {
            return;
        }

        var amount =
            RollEffectValue(
                context,
                source,
                effect
            ) *
            roll.AmountMultiplier;

        _absorbManager.ApplyAbsorb(
            context,
            target,
            effect.AbsorbKey!,
            effect.AbsorbKey!,
            amount,
            effect.DurationSeconds!.Value,
            effect.AbsorbStackingMode,
            effect.MaxStacks,
            source.Key,
            ability.Key,
            effect.Key
        );
    }

    private void ApplyResourceChange(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        AbilityDefinition ability,
        AbilityEffectDefinition effect,
        Guid abilityExecutionId)
    {
        var roll =
            _combatRollResolver.Resolve(
                context,
                source,
                target,
                ability,
                effect
            );

        context.RecordAbilityEffectResult(
            abilityExecutionId, effect.Key, roll, target.Key
        );

        if (!roll.Landed)
        {
            return;
        }

        if (!target.Resources.TryGetValue(
                effect.ResourceKey!,
                out var resource))
        {
            throw new InvalidOperationException(
                $"Resource change effect '{effect.Key}' on ability '{ability.Key}' requires resource '{effect.ResourceKey}' on target actor '{target.Key}'."
            );
        }

        var amount =
            RollEffectValue(
                context,
                source,
                effect
            );

        var result =
            ResourceManipulator.Apply(
                resource,
                effect.ResourceChangeOperation,
                amount,
                effect.ResourceAmountIsPercentOfMaximum
            );

        if (result.Delta == 0m)
        {
            return;
        }

        context.EmitEvent(
            new CombatEvent
            {
                TimeSeconds =
                    context.CurrentTimeSeconds,

                Type =
                    CombatEventType.ResourceChanged,

                SourceActorKey =
                    source.Key,

                TargetActorKey =
                    target.Key,

                AbilityKey =
                    ability.Key,

                AbilityExecutionId =
                    abilityExecutionId,

                EffectKey =
                    effect.Key,

                ResourceKey =
                    resource.ResourceKey,

                ResourceTotalAfter =
                    result.CurrentValue,

                Amount =
                    result.Delta,

                Description =
                    $"{ability.Name} changed {target.Name}'s {resource.ResourceKey} from {result.PreviousValue} to {result.CurrentValue} using '{effect.ResourceChangeOperation}'."
            }
        );
    }

    private void ApplyExplicitAura(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        AbilityDefinition ability,
        AbilityEffectDefinition effect,
        Guid abilityExecutionId)
    {
        var roll =
            _combatRollResolver.Resolve(
                context,
                source,
                target,
                ability,
                effect
            );

        context.RecordAbilityEffectResult(
            abilityExecutionId, effect.Key, roll, target.Key
        );

        if (!roll.Landed)
        {
            return;
        }

        var auraDefinition =
            new AuraDefinition
            {
                Key =
                    effect.AuraKey!,

                Name =
                    effect.AuraKey!,

                DurationSeconds =
                    effect.DurationSeconds!.Value,

                StackingMode =
                    effect.AuraStackingMode,

                MaxStacks =
                    effect.MaxStacks,

                HealingReceivedMultiplier =
                    effect.HealingReceivedMultiplier,

                Tags =
                    effect.Tags.ToList()
            };

        _auraManager.ApplyAura(
            context,
            target,
            auraDefinition,
            source.Key,
            ability.Key,
            effect.Key
        );
    }

    private void ApplyExplicitAuraRemoval(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        AbilityDefinition ability,
        AbilityEffectDefinition effect,
        Guid abilityExecutionId)
    {
        var roll =
            _combatRollResolver.Resolve(
                context,
                source,
                target,
                ability,
                effect
            );

        context.RecordAbilityEffectResult(
            abilityExecutionId, effect.Key, roll, target.Key
        );

        if (!roll.Landed)
        {
            return;
        }

        _auraManager.RemoveAuras(
            context,
            target,
            effect.AuraKey!,
            effect.RemoveAuraOnlyFromSource
                ? source.Key
                : null,
            $"removed by {ability.Name}"
        );
    }

    private void ApplyTaunt(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        AbilityDefinition ability,
        AbilityEffectDefinition effect,
        Guid abilityExecutionId)
    {
        var roll =
            _combatRollResolver.Resolve(
                context,
                source,
                target,
                ability,
                effect
            );

        context.RecordAbilityEffectResult(
            abilityExecutionId, effect.Key, roll, target.Key
        );

        if (!roll.Landed)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(
                effect.TauntThreatOperation))
        {
            var amount =
                string.Equals(
                    effect.TauntThreatOperation,
                    ThreatManipulationOperationTypes.MatchHighest,
                    StringComparison.OrdinalIgnoreCase)
                    ? 0m
                    : RollEffectValue(
                        context,
                        source,
                        effect
                    );

            var threatResult =
                ThreatManipulator.Apply(
                    context,
                    target,
                    source,
                    effect.TauntThreatOperation,
                    amount
                );

            if (threatResult.Delta != 0m)
            {
                context.EmitEvent(
                    new CombatEvent
                    {
                        TimeSeconds =
                            context.CurrentTimeSeconds,

                        Type =
                            CombatEventType.ThreatChanged,

                        SourceActorKey =
                            source.Key,

                        TargetActorKey =
                            target.Key,

                        AbilityKey =
                            ability.Key,

                        AbilityExecutionId =
                            abilityExecutionId,

                        EffectKey =
                            effect.Key,

                        Amount =
                            threatResult.Delta,

                        Description =
                            $"{ability.Name} changed {source.Name}'s threat on {target.Name} from {threatResult.PreviousThreat} to {threatResult.CurrentThreat} using taunt operation '{effect.TauntThreatOperation}'."
                    }
                );
            }
        }

        _forcedTargetManager.ApplyForcedTarget(
            context,
            target,
            source,
            effect.DurationSeconds!.Value,
            source.Key,
            ability.Key,
            effect.Key
        );
    }

    private static void ApplyThreat(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        AbilityDefinition ability,
        AbilityEffectDefinition effect,
        Guid abilityExecutionId)
    {
        var amount =
            string.Equals(
                effect.ThreatOperation,
                ThreatManipulationOperationTypes.MatchHighest,
                StringComparison.OrdinalIgnoreCase)
                ? 0m
                : RollEffectValue(
                    context,
                    source,
                    effect
                );

        var result =
            ThreatManipulator.Apply(
                context,
                target,
                source,
                effect.ThreatOperation,
                amount
            );

        context.RecordAbilityEffectResult(
            abilityExecutionId, effect.Key, CombatRollResult.Hit(), target.Key
        );

        if (result.Delta == 0m)
        {
            return;
        }

        context.EmitEvent(
            new CombatEvent
            {
                TimeSeconds =
                    context.CurrentTimeSeconds,

                Type =
                    CombatEventType.ThreatChanged,

                SourceActorKey =
                    source.Key,

                TargetActorKey =
                    target.Key,

                AbilityKey =
                    ability.Key,

                AbilityExecutionId =
                    abilityExecutionId,

                EffectKey =
                    effect.Key,

                Amount =
                    result.Delta,

                Description =
                    $"{ability.Name} changed {source.Name}'s threat on {target.Name} from {result.PreviousThreat} to {result.CurrentThreat} using '{effect.ThreatOperation}'."
            }
        );
    }

    private CombatRollResult ApplyPeriodicEffect(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        AbilityDefinition ability,
        AbilityEffectDefinition effect,
        Guid abilityExecutionId)
    {
        // When an effect already depends on a landed direct impact (e.g.
        // Serpent Sting), that impact owns the initial hit check. Standalone
        // harmful DoTs get ONE application check. The aura's later ticks
        // can crit independently but must not reroll the initial miss.
        if (effect.EffectType==AbilityEffectTypes.PeriodicDamage &&
            string.IsNullOrWhiteSpace(effect.DependsOnEffectKey) &&
            (effect.CanMiss || effect.CanBeDodged || effect.CanBeParried))
        {
            var applicationRoll=_combatRollResolver.Resolve(
                context,source,target,ability,CreatePeriodicHitProbe(effect),
                CombatEffectDeliveryType.Direct);
            if(!applicationRoll.Landed)
            {
                context.EmitEvent(new CombatEvent {
                    TimeSeconds=context.CurrentTimeSeconds,
                    Type=CombatEventType.Damage,
                    SourceActorKey=source.Key,TargetActorKey=target.Key,
                    AbilityKey=ability.Key,AbilityExecutionId=abilityExecutionId,
                    EffectKey=effect.Key,SchoolKey=effect.SchoolKey,
                    ResolutionType=effect.ResolutionType,
                    WeaponHandKey=effect.WeaponHandKey,
                    MitigationType=effect.MitigationType,
                    ResultKey=applicationRoll.ResultKey,
                    RawAmount=0m,MitigatedAmount=0m,
                    Amount=0m,EffectDeliveryType=CombatEffectDeliveryType.Direct,
                    Description=$"{ability.Name} failed to apply to {target.Name} ({applicationRoll.ResultKey})."
                });
                return applicationRoll;
            }
        }
        var duration =
            Math.Max(
                0m,
                effect.DurationSeconds ?? 0m
            );

        var tickInterval =
            Math.Max(
                0m,
                effect.TickIntervalSeconds ?? 0m
            );

        if (
            duration <= 0m ||
            tickInterval <= 0m)
        {
            // Validation normally rejects this configuration. Keep a
            // non-null outcome for defensive execution paths.
            return CombatRollResult.Hit();
        }

        var auraDefinition =
            new AuraDefinition
            {
                Key =
                    string.IsNullOrWhiteSpace(
                        effect.AuraKey)
                        ? effect.Key
                        : effect.AuraKey,

                Name =
                    string.IsNullOrWhiteSpace(
                        effect.AuraKey)
                        ? effect.Key
                        : effect.AuraKey,

                DurationSeconds =
                    duration,

                PeriodicTickIntervalSeconds =
                    tickInterval,

                IncludeExpirationBoundaryTick =
                    effect.IncludeExpirationBoundaryTick,

                StackingMode =
                    effect.AuraStackingMode,

                MaxStacks =
                    Math.Max(
                        1,
                        effect.MaxStacks
                    ),

                Tags =
                    effect.Tags.ToList()
            };

        var aura =
            _auraManager.ApplyAura(
                context,
                target,
                auraDefinition,
                source.Key,
                ability.Key,
                effect.Key,
                scheduleExpiration: false
            );

        aura.PeriodicExecutionId = abilityExecutionId;
        PeriodicEffectScheduler.ScheduleTicks(
            context,
            source,
            target,
            ability,
            effect,
            aura,
            abilityExecutionId
        );

        _auraManager.ScheduleExpiration(
            context,
            aura
        );
        return CombatRollResult.Hit();
    }

    // Roll-only view: use the same school, hand and skill context without
    // allowing a DoT APPLICATION itself to consume a critical-strike roll.
    // Every landed tick retains the original effect's critical eligibility.
    private static AbilityEffectDefinition CreatePeriodicTickRollEffect(
        AbilityEffectDefinition effect) => new()
    {
        Key=effect.Key,
        EffectType=effect.EffectType,
        TargetType=effect.TargetType,
        SchoolKey=effect.SchoolKey,
        WeaponHandKey=effect.WeaponHandKey,
        ResolutionType=effect.ResolutionType,
        AttackSkillStatKey=effect.AttackSkillStatKey,
        TargetDefenseSkillStatKey=effect.TargetDefenseSkillStatKey,
        MitigationType=effect.MitigationType,
        CanMiss=false,CanBeDodged=false,CanBeParried=false,
        CanBeBlocked=false,CanGlance=false,CanCrush=false,
        CanCrit=effect.CanCrit,
        BonusCriticalChancePercent=effect.BonusCriticalChancePercent,
        BonusCriticalDamagePercent=effect.BonusCriticalDamagePercent,
        CriticalDamageBonusRequiredSourceAuraKeys=
            effect.CriticalDamageBonusRequiredSourceAuraKeys,
        Tags=effect.Tags.ToList()
    };

    private static AbilityEffectDefinition CreatePeriodicHitProbe(
        AbilityEffectDefinition effect) => new()
    {
        Key=effect.Key,
        EffectType=effect.EffectType,
        TargetType=effect.TargetType,
        SchoolKey=effect.SchoolKey,
        WeaponHandKey=effect.WeaponHandKey,
        ResolutionType=effect.ResolutionType,
        AttackSkillStatKey=effect.AttackSkillStatKey,
        TargetDefenseSkillStatKey=effect.TargetDefenseSkillStatKey,
        MitigationType=effect.MitigationType,
        CanMiss=effect.CanMiss,
        CanBeDodged=effect.CanBeDodged,
        CanBeParried=effect.CanBeParried,
        CanBeBlocked=false,
        CanGlance=false,CanCrush=false,CanCrit=false,
        Tags=effect.Tags.ToList()
    };

    private void ProcessPeriodicTick(
        SimulationContext context,
        CombatEvent combatEvent)
    {
        if (combatEvent.RequiredChannelExecutionId is Guid channel &&
            context.GetAbilityExecution(channel)?.IsChanneling != true) return;

        var source =
            GetSourceActor(
                context,
                combatEvent
            );

        var target =
            GetTargetActor(
                context,
                combatEvent
            );

        if (
            source is null ||
            target is null ||
            !source.IsAlive ||
            !target.IsAlive ||
            string.IsNullOrWhiteSpace(
                combatEvent.AbilityKey) ||
            string.IsNullOrWhiteSpace(
                combatEvent.EffectKey) ||
            !combatEvent.AuraInstanceId.HasValue
        )
        {
            return;
        }

        var aura =
            target.ActiveAuras
                .FirstOrDefault(candidate =>
                    candidate.InstanceId ==
                    combatEvent.AuraInstanceId.Value
                );

        if (
            aura is null ||
            !aura.CanProcessPeriodicTickAt(
                context.CurrentTimeSeconds))
        {
            return;
        }

        if (!source.Abilities.TryGetValue(
                combatEvent.AbilityKey,
                out var abilityState))
        {
            return;
        }

        var effect = combatEvent.LaunchedEffect ??
            abilityState.Definition.Effects
                .FirstOrDefault(candidate =>
                    string.Equals(
                        candidate.Key,
                        combatEvent.EffectKey,
                        StringComparison.OrdinalIgnoreCase
                    )
                );

        if (effect is null)
        {
            return;
        }

        switch (effect.EffectType)
        {
            case AbilityEffectTypes.PeriodicDamage:
                if (aura.RollingDamageRemaining.HasValue)
                {
                    if (aura.RollingTicksRemaining <= 0)
                    {
                        break;
                    }

                    // Quantize nonfinal ticks so that repeating decimal
                    // divisions do not introduce tiny cumulative errors.
                    // The final tick spends the exact remaining snapshot
                    // balance, conserving the rolling damage pool. On refresh,
                    // stale ticks are skipped by the aura's new instance ID.
                    const int rollingTickPrecision = 12;
                    var tickBaseDamage = aura.RollingTicksRemaining == 1
                        ? aura.RollingDamageRemaining.Value
                        : Math.Round(
                            aura.RollingDamageRemaining.Value /
                            aura.RollingTicksRemaining,
                            rollingTickPrecision,
                            MidpointRounding.ToEven);

                    aura.RollingDamageRemaining = Math.Max(
                        0m, aura.RollingDamageRemaining.Value - tickBaseDamage);
                    aura.RollingTicksRemaining--;

                    ApplyDamage(
                        context, source, target,
                        abilityState.Definition, effect,
                        combatEvent.AbilityExecutionId,
                        deliveryType: CombatEffectDeliveryType.Periodic,
                        snapshottedBaseDamage: tickBaseDamage);
                }
                else
                {
                    ApplyDamage(
                        context,
                        source,
                        target,
                        abilityState.Definition,
                        effect,
                        combatEvent.AbilityExecutionId,
                        deliveryType: CombatEffectDeliveryType.Periodic);
                }
                break;

            case AbilityEffectTypes.PeriodicHealing:
                ApplyHealing(
                    context,
                    source,
                    target,
                    abilityState.Definition,
                    effect,
                    combatEvent.AbilityExecutionId,
                    deliveryType:
                        CombatEffectDeliveryType.Periodic
                );
                break;

            case AbilityEffectTypes.PeriodicResourceChange:
                if (combatEvent.AbilityExecutionId.HasValue)
                {
                    ApplyResourceChange(
                        context,
                        source,
                        target,
                        abilityState.Definition,
                        effect,
                        combatEvent.AbilityExecutionId.Value
                    );
                }
                break;
        }
    }

    private CombatRollResult ApplyDamage(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        AbilityDefinition ability,
        AbilityEffectDefinition effect,
        Guid? abilityExecutionId,
        CombatEffectDeliveryType deliveryType,
        decimal damageValueMultiplier = 1m,
        decimal? snapshottedBaseDamage = null)
    {
        // The aura already passed its application hit table. Periodic
        // occurrences may crit per Forever, but do not reroll miss/dodge/
        // parry. Channels still use their ordinary per-tick roll rules.
        var rollEffect=deliveryType==CombatEffectDeliveryType.Periodic
            ? CreatePeriodicTickRollEffect(effect) : effect;
        // Same-timestamp events can start another spell before an earlier
        // impact resolves. Preserve this effect's execution ID around the
        // roll rather than reading the actor's latest CurrentCastExecutionId.
        var previous=context.CurrentResolvingAbilityExecutionId;
        context.CurrentResolvingAbilityExecutionId=abilityExecutionId;
        CombatRollResult roll;
        try
        {
            roll=_combatRollResolver.Resolve(
                context,source,target,ability,rollEffect,deliveryType);
        }
        finally
        {
            context.CurrentResolvingAbilityExecutionId=previous;
        }

        if (
            abilityExecutionId.HasValue &&
            deliveryType ==
                CombatEffectDeliveryType.Direct)
        {
            context.RecordAbilityEffectResult(
            abilityExecutionId.Value, effect.Key, roll, target.Key
        );
        }

        if (!roll.Landed)
        {
            context.EmitEvent(
                new CombatEvent
                {
                    TimeSeconds =
                        context.CurrentTimeSeconds,

                    Type =
                        CombatEventType.Damage,

                    SourceActorKey =
                        source.Key,

                    TargetActorKey =
                        target.Key,

                    AbilityKey =
                        ability.Key,

                    AbilityExecutionId =
                        abilityExecutionId,

                    EffectKey =
                        effect.Key,

                    SchoolKey =
                        effect.SchoolKey,

                    ResolutionType = effect.ResolutionType,
                    WeaponHandKey = effect.WeaponHandKey,
                    // Preserve the declared damage-school mitigation contract
                    // even when the combat roll misses. Rage/resource consumers
                    // must distinguish armor from absorbs and magic reductions.
                    MitigationType = effect.MitigationType,

                    ResultKey =
                        roll.ResultKey,

                    RawAmount = 0m,

                    MitigatedAmount = 0m,

                    MitigationPercent = 0m,

                    Amount = 0m,

                    IsCritical = false,

                    EffectDeliveryType =
                        deliveryType,

                    Description =
                        DescribeAvoidedDamage(
                            ability,
                            target,
                            roll
                        )
                }
            );

            return roll;
        }

        if (abilityExecutionId.HasValue && deliveryType == CombatEffectDeliveryType.Direct &&
            ability.AdditionalResourceConsumptions.Count > 0 &&
            context.GetAbilityExecution(abilityExecutionId.Value) is { } landedExecution)
            ConsumeAdditionalResources(context, source, ability, landedExecution, effect.Key);

        var baseAmount =
            snapshottedBaseDamage ??
            RollEffectValue(
                context,
                source,
                effect,
                GetScalingCoefficientMultiplier(
                    context,
                    ability,
                    effect,
                    abilityExecutionId,
                    deliveryType
                )
            );

        if (
            abilityExecutionId.HasValue &&
            !string.IsNullOrWhiteSpace(
                effect.ConsumedResourceScalingKey) &&
            effect.ConsumedResourceScalingCoefficient != 0m)
        {
            var execution =
                context.GetAbilityExecution(
                    abilityExecutionId.Value
                );

            if (execution is not null)
            {
                baseAmount +=
                    execution.GetAdditionalResourceConsumed(
                        effect.ConsumedResourceScalingKey
                    ) *
                    effect.ConsumedResourceScalingCoefficient;
            }
        }

        var configuredDamageMultiplier =
            Math.Max(
                0m,
                effect.DamageMultiplier
            );

        if (!string.IsNullOrWhiteSpace(effect.DamageMultiplierStatKey))
        {
            configuredDamageMultiplier *=
                Math.Max(
                    0m,
                    1m +
                    source.Stats.Get(effect.DamageMultiplierStatKey) /
                    100m
                );
        }

        // Source-owned target vulnerabilities affect real impacts, including
        // background/periodic damage, without leaking to another actor or school.
        // IsActiveAt makes expiry independent of same-timestamp queue ordering.
        var applyVulnerabilities = !snapshottedBaseDamage.HasValue ||
            !effect.SnapshotIncludesTargetVulnerabilities;
        foreach (var aura in target.ActiveAuras)
            if (applyVulnerabilities && aura.Definition.SourceOwnedDamageMultiplier != 1m &&
                !string.IsNullOrWhiteSpace(aura.Definition.SourceOwnedDamageSchoolKey) &&
                string.Equals(aura.SourceActorKey, source.Key, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(aura.TargetActorKey, target.Key, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(aura.Definition.SourceOwnedDamageSchoolKey, effect.SchoolKey,
                    StringComparison.OrdinalIgnoreCase) &&
                aura.IsActiveAt(context.CurrentTimeSeconds))
                configuredDamageMultiplier *= Math.Max(0m, aura.Definition.SourceOwnedDamageMultiplier);

        // Shared temporary physical-damage modifier (Death Wish, future class cooldowns).
        // Applied once for both active attacks and the background auto-attack path.
        if (!effect.IgnoreSourcePhysicalDamageBonus &&
            (string.Equals(effect.SchoolKey, "physical", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(effect.MitigationType, DamageMitigationTypes.Armor, StringComparison.OrdinalIgnoreCase)))
            configuredDamageMultiplier *= Math.Max(0m,
                1m + source.Stats.Get("physical-damage-bonus-percent") / 100m);

        // CP173: only a specifically source-owned, live target aura grants
        // the published external Curse of the Elements magic vulnerability.
        // This is checked at actual impact time so timed expiry and different
        // target actors cannot leak a modifier into unrelated damage.
        if(applyVulnerabilities && source.TeamKey!=target.TeamKey &&
            !string.Equals(effect.SchoolKey,"physical",StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(effect.SchoolKey,"healing",StringComparison.OrdinalIgnoreCase) &&
            target.ActiveAuras.Any(a=>a.Definition.Key=="cp173-curse-of-elements" &&
                a.SourceActorKey=="configured-external" &&
                a.IsActiveAt(context.CurrentTimeSeconds)))
            configuredDamageMultiplier*=Math.Max(0m,1m+
                target.Stats.Get("external-magic-vulnerability-percent")/100m);

        var rawAmount =
            baseAmount *
            configuredDamageMultiplier *
            Math.Max(
                0m,
                damageValueMultiplier
            ) *
            roll.AmountMultiplier;

        var mitigation =
            _damageMitigationResolver.Resolve(
                context,
                source,
                target,
                ability,
                effect,
                rawAmount
            );

        var targetWasAlive =
            target.IsAlive;

        var blockedAmount =
            roll.IsBlocked
                ? Math.Min(
                    mitigation.FinalAmount,
                    roll.BlockValue
                )
                : 0m;

        var postBlockAmount =
            Math.Max(
                0m,
                mitigation.FinalAmount -
                blockedAmount
            );

        var damageResult =
            _absorbManager.ApplyDamage(
                context,
                target,
                postBlockAmount,
                source.Key,
                ability.Key,
                effect.Key
            );

        var actualDamage =
            damageResult.HealthDamage;

        context.EmitEvent(
            new CombatEvent
            {
                TimeSeconds =
                    context.CurrentTimeSeconds,

                Type =
                    CombatEventType.Damage,

                SourceActorKey =
                    source.Key,

                TargetActorKey =
                    target.Key,

                AbilityKey =
                    ability.Key,

                AbilityExecutionId =
                    abilityExecutionId,

                EffectKey =
                    effect.Key,

                SchoolKey =
                    effect.SchoolKey,

                ResolutionType = effect.ResolutionType,
                WeaponHandKey = effect.WeaponHandKey,
                // Actual mitigation was resolved above; consumers such as
                // normalized incoming Rage need its type as well as its value.
                MitigationType = effect.MitigationType,

                ResultKey =
                    roll.ResultKey,

                RawAmount =
                    mitigation.RawAmount,

                MitigatedAmount =
                    mitigation.MitigatedAmount,

                MitigationPercent =
                    mitigation.ReductionPercent,

                BlockedAmount =
                    blockedAmount,

                AbsorbedAmount =
                    damageResult.AbsorbedDamage,

                Amount =
                    actualDamage,

                IsCritical =
                    roll.IsCritical,

                EffectDeliveryType =
                    deliveryType,

                Description =
                    roll.IsCritical
                        ? $"{ability.Name} critically hit {target.Name} for {actualDamage:0.##} damage."
                        : roll.IsCrushing
                            ? $"{ability.Name} dealt a crushing blow to {target.Name} for {actualDamage:0.##} damage."
                            : roll.IsGlancing
                                ? $"{ability.Name} landed a glancing blow on {target.Name} for {actualDamage:0.##} damage."
                                : roll.IsBlocked
                                    ? $"{target.Name} blocked {blockedAmount:0.##} damage from {ability.Name} and took {actualDamage:0.##} damage."
                                    : $"{ability.Name} dealt {actualDamage:0.##} damage to {target.Name}."
            }
        );

        if (
            targetWasAlive &&
            !target.IsAlive)
        {
            context.EmitEvent(
                new CombatEvent
                {
                    TimeSeconds =
                        context.CurrentTimeSeconds,

                    Type =
                        CombatEventType.ActorDied,

                    SourceActorKey =
                        source.Key,

                    TargetActorKey =
                        target.Key,

                    AbilityKey =
                        ability.Key,

                    AbilityExecutionId =
                        abilityExecutionId,

                    EffectKey =
                        effect.Key,

                    Description =
                        $"{target.Name} died."
                }
            );
        }

        return roll;
    }

    private void ApplyHealing(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        AbilityDefinition ability,
        AbilityEffectDefinition effect,
        Guid? abilityExecutionId,
        CombatEffectDeliveryType deliveryType)
    {
        // HoT ticks have already been applied to an ally and can crit, but
        // they cannot independently miss on each subsequent periodic pulse.
        var rollEffect=deliveryType==CombatEffectDeliveryType.Periodic
            ? CreatePeriodicTickRollEffect(effect) : effect;
        // Same-timestamp events can start another spell before an earlier
        // impact resolves. Preserve this effect's execution ID around the
        // roll rather than reading the actor's latest CurrentCastExecutionId.
        var previous=context.CurrentResolvingAbilityExecutionId;
        context.CurrentResolvingAbilityExecutionId=abilityExecutionId;
        CombatRollResult roll;
        try
        {
            roll=_combatRollResolver.Resolve(
                context,source,target,ability,rollEffect,deliveryType);
        }
        finally
        {
            context.CurrentResolvingAbilityExecutionId=previous;
        }

        if (
            abilityExecutionId.HasValue &&
            deliveryType ==
                CombatEffectDeliveryType.Direct)
        {
            context.RecordAbilityEffectResult(
            abilityExecutionId.Value, effect.Key, roll, target.Key
        );
        }

        if (!roll.Landed)
        {
            context.EmitEvent(
                new CombatEvent
                {
                    TimeSeconds =
                        context.CurrentTimeSeconds,

                    Type =
                        CombatEventType.Healing,

                    SourceActorKey =
                        source.Key,

                    TargetActorKey =
                        target.Key,

                    AbilityKey =
                        ability.Key,

                    AbilityExecutionId =
                        abilityExecutionId,

                    EffectKey =
                        effect.Key,

                    SchoolKey =
                        effect.SchoolKey,

                    ResultKey =
                        roll.ResultKey,

                    RawAmount = 0m,

                    Amount = 0m,

                    EffectDeliveryType =
                        deliveryType,

                    Description =
                        $"{ability.Name} failed to affect {target.Name}."
                }
            );

            return;
        }

        var baseAmount =
            RollEffectValue(
                context,
                source,
                effect,
                GetScalingCoefficientMultiplier(
                    context,
                    ability,
                    effect,
                    abilityExecutionId,
                    deliveryType
                )
            );

        var rawAmount =
            HealingReceivedModifiers.Apply(target, context.CurrentTimeSeconds,
                baseAmount * roll.AmountMultiplier);

        var effectiveHealing =
            target.Heal(
                rawAmount
            );

        var overhealing =
            Math.Max(
                0m,
                rawAmount - effectiveHealing
            );

        context.EmitEvent(
            new CombatEvent
            {
                TimeSeconds =
                    context.CurrentTimeSeconds,

                Type =
                    CombatEventType.Healing,

                SourceActorKey =
                    source.Key,

                TargetActorKey =
                    target.Key,

                AbilityKey =
                    ability.Key,

                AbilityExecutionId =
                    abilityExecutionId,

                EffectKey =
                    effect.Key,

                SchoolKey =
                    effect.SchoolKey,

                ResultKey =
                    roll.ResultKey,

                RawAmount =
                    rawAmount,

                Amount =
                    effectiveHealing,

                OverhealingAmount =
                    overhealing,

                IsCritical =
                    roll.IsCritical,

                EffectDeliveryType =
                    deliveryType,

                Description =
                    roll.IsCritical
                        ? $"{ability.Name} critically healed {target.Name} for {effectiveHealing:0.##}."
                        : $"{ability.Name} healed {target.Name} for {effectiveHealing:0.##}."
            }
        );
    }

    private static string DescribeAvoidedDamage(
        AbilityDefinition ability,
        SimulationActorState target,
        CombatRollResult roll)
    {
        if (string.Equals(
                roll.ResultKey,
                CombatResultTypes.Dodge,
                StringComparison.OrdinalIgnoreCase))
        {
            return
                $"{target.Name} dodged {ability.Name}.";
        }

        if (string.Equals(
                roll.ResultKey,
                CombatResultTypes.Parry,
                StringComparison.OrdinalIgnoreCase))
        {
            return
                $"{target.Name} parried {ability.Name}.";
        }

        if (string.Equals(
                roll.ResultKey,
                CombatResultTypes.Miss,
                StringComparison.OrdinalIgnoreCase))
        {
            return
                $"{ability.Name} missed {target.Name}.";
        }

        return
            $"{ability.Name} was avoided by {target.Name} ({roll.ResultKey}).";
    }

    private static bool IsDependencySatisfied(
        SimulationContext context,
        Guid abilityExecutionId,
        AbilityEffectDefinition effect,
        string targetActorKey)
    {
        if (string.IsNullOrWhiteSpace(
                effect.DependsOnEffectKey))
        {
            return true;
        }

        if (!context.TryGetAbilityEffectResult(
                abilityExecutionId,
                effect.DependsOnEffectKey,
                out var dependencyResult,
                targetActorKey) ||
            dependencyResult is null)
        {
            return false;
        }

        var condition =
            string.IsNullOrWhiteSpace(
                effect.DependencyCondition)
                ? EffectDependencyConditions.Landed
                : effect.DependencyCondition;

        return condition.ToLowerInvariant() switch
        {
            EffectDependencyConditions.Landed =>
                dependencyResult.Landed,

            EffectDependencyConditions.Critical =>
                dependencyResult.IsCritical,

            EffectDependencyConditions.Missed =>
                !dependencyResult.Landed &&
                string.Equals(
                    dependencyResult.ResultKey,
                    CombatResultTypes.Miss,
                    StringComparison.OrdinalIgnoreCase
                ),

            EffectDependencyConditions.Avoided =>
                !dependencyResult.Landed,

            EffectDependencyConditions.Dodged =>
                !dependencyResult.Landed &&
                string.Equals(
                    dependencyResult.ResultKey,
                    CombatResultTypes.Dodge,
                    StringComparison.OrdinalIgnoreCase
                ),

            EffectDependencyConditions.Parried =>
                !dependencyResult.Landed &&
                string.Equals(
                    dependencyResult.ResultKey,
                    CombatResultTypes.Parry,
                    StringComparison.OrdinalIgnoreCase
                ),

            EffectDependencyConditions.Blocked =>
                dependencyResult.Landed &&
                string.Equals(
                    dependencyResult.ResultKey,
                    CombatResultTypes.Block,
                    StringComparison.OrdinalIgnoreCase
                ),

            EffectDependencyConditions.Glancing =>
                dependencyResult.Landed &&
                string.Equals(
                    dependencyResult.ResultKey,
                    CombatResultTypes.Glancing,
                    StringComparison.OrdinalIgnoreCase
                ),

            EffectDependencyConditions.Crushing =>
                dependencyResult.Landed &&
                string.Equals(
                    dependencyResult.ResultKey,
                    CombatResultTypes.Crushing,
                    StringComparison.OrdinalIgnoreCase
                ),

            _ => false
        };
    }

    private static IReadOnlyList<AbilityEffectDefinition>
        OrderEffectsByDependencies(
            IReadOnlyList<AbilityEffectDefinition> effects)
    {
        var lookup =
            effects
                .Where(effect =>
                    !string.IsNullOrWhiteSpace(
                        effect.Key))
                .ToDictionary(
                    effect => effect.Key,
                    StringComparer.OrdinalIgnoreCase
                );

        var ordered =
            new List<AbilityEffectDefinition>();

        var visited =
            new HashSet<string>(
                StringComparer.OrdinalIgnoreCase
            );

        var visiting =
            new HashSet<string>(
                StringComparer.OrdinalIgnoreCase
            );

        foreach (var effect in effects)
        {
            Visit(
                effect,
                lookup,
                ordered,
                visited,
                visiting
            );
        }

        return ordered;
    }

    private static void Visit(
        AbilityEffectDefinition effect,
        Dictionary<string, AbilityEffectDefinition> lookup,
        List<AbilityEffectDefinition> ordered,
        HashSet<string> visited,
        HashSet<string> visiting)
    {
        if (visited.Contains(effect.Key))
        {
            return;
        }

        if (!visiting.Add(effect.Key))
        {
            throw new InvalidOperationException(
                $"Effect dependency cycle detected at '{effect.Key}'."
            );
        }

        if (
            !string.IsNullOrWhiteSpace(
                effect.DependsOnEffectKey) &&
            lookup.TryGetValue(
                effect.DependsOnEffectKey,
                out var dependencyEffect)
        )
        {
            Visit(
                dependencyEffect,
                lookup,
                ordered,
                visited,
                visiting
            );
        }

        visiting.Remove(effect.Key);
        visited.Add(effect.Key);
        ordered.Add(effect);
    }

    private static decimal GetEffectiveTravelTime(
        AbilityEffectDefinition effect,
        Dictionary<string, AbilityEffectDefinition> lookup,
        HashSet<string> visiting)
    {
        if (!visiting.Add(effect.Key))
        {
            throw new InvalidOperationException(
                $"Effect dependency cycle detected at '{effect.Key}'."
            );
        }

        var effectiveTravelTime =
            Math.Max(
                0m,
                effect.TravelTimeSeconds
            );

        if (
            !string.IsNullOrWhiteSpace(
                effect.DependsOnEffectKey) &&
            lookup.TryGetValue(
                effect.DependsOnEffectKey,
                out var dependencyEffect)
        )
        {
            effectiveTravelTime =
                Math.Max(
                    effectiveTravelTime,
                    GetEffectiveTravelTime(
                        dependencyEffect,
                        lookup,
                        visiting
                    )
                );
        }

        visiting.Remove(effect.Key);

        return effectiveTravelTime;
    }

    private static void ConsumeAdditionalResources(
        SimulationContext context,
        SimulationActorState source,
        AbilityDefinition ability,
        AbilityExecutionState execution,
        string? landedEffectKey = null)
    {
        foreach (var consumption in ability.AdditionalResourceConsumptions)
        {
            if (!string.Equals(consumption.OnLandedEffectKey, landedEffectKey, StringComparison.OrdinalIgnoreCase) ||
                (landedEffectKey is not null && execution.AdditionalResourcesConsumed.ContainsKey(consumption.ResourceKey)))
                continue;

            if (!source.Resources.TryGetValue(
                    consumption.ResourceKey,
                    out var resource))
            {
                continue;
            }

            var amount =
                consumption.MaximumAmount.HasValue
                    ? Math.Min(
                        resource.Current,
                        Math.Max(0m, consumption.MaximumAmount.Value)
                    )
                    : resource.Current;

            if (amount <= 0m)
            {
                execution.RecordAdditionalResourceConsumed(
                    consumption.ResourceKey,
                    0m
                );

                continue;
            }

            resource.Spend(amount);

            execution.RecordAdditionalResourceConsumed(
                consumption.ResourceKey,
                amount
            );

            context.EmitEvent(
                new CombatEvent
                {
                    TimeSeconds = context.CurrentTimeSeconds,
                    Type = CombatEventType.ResourceChanged,
                    SourceActorKey = source.Key,
                    TargetActorKey = source.Key,
                    AbilityKey = ability.Key,
                    AbilityExecutionId = execution.Id,
                    ResourceKey = resource.ResourceKey,
                    Amount = -amount,
                    ResourceTotalAfter = resource.Current,
                    Description =
                        $"{source.Name} spent an additional {amount:0.##} {resource.ResourceKey} on {ability.Name}."
                }
            );
        }
    }

    private bool TrySpendResourceCosts(
        SimulationContext context,
        SimulationActorState source,
        AbilityDefinition ability)
    {
        _resourceCostPolicy?.Invoke()?.Synchronize(context, source, ability);
        var combinedCosts=ResourceAvailabilityCalculator.ResolveCombinedCosts(
            source,ability.ResourceCosts);
        if(combinedCosts is null)return false;
        // Validate every aggregate before spending any resource. The old
        // per-component validation could spend the first cost and fail on
        // a later cost of the same resource.
        foreach(var (resourceKey,cost) in combinedCosts)
            if(!source.Resources[resourceKey].CanSpend(cost))return false;

        foreach(var (resourceKey,cost) in combinedCosts)
        {
            var resource=source.Resources[resourceKey];
            if(!resource.Spend(cost))
                throw new InvalidOperationException(
                    $"Validated resource spend unexpectedly failed for '{resourceKey}'.");
            context.EmitEvent(new CombatEvent {
                TimeSeconds=context.CurrentTimeSeconds,
                Type=CombatEventType.ResourceChanged,
                SourceActorKey=source.Key,TargetActorKey=source.Key,
                AbilityKey=ability.Key,ResourceKey=resource.ResourceKey,
                ResourceTotalAfter=resource.Current,
                Amount=-cost,
                Description=$"{source.Name} spent {cost:0.##} {resource.ResourceKey}."
            });
        }
        return true;
    }

    private static decimal RollEffectValue(
        SimulationContext context,
        SimulationActorState source,
        AbilityEffectDefinition effect,
        decimal scalingCoefficientMultiplier = 1m)
    {
        var minimum =
            Math.Min(
                effect.MinimumValue,
                effect.MaximumValue
            );

        var maximum =
            Math.Max(
                effect.MinimumValue,
                effect.MaximumValue
            );

        decimal rolledValue;

        if (minimum == maximum)
        {
            rolledValue = minimum;
        }
        else
        {
            var randomValue =
                (decimal)context.Random.NextDouble();

            rolledValue =
                minimum +
                (maximum - minimum) *
                randomValue;
        }

        if (
            !string.IsNullOrWhiteSpace(
                effect.ScalingStatKey) &&
            effect.ScalingCoefficient != 0m)
        {
            rolledValue +=
                source.Stats.Get(
                    effect.ScalingStatKey
                ) *
                effect.ScalingCoefficient *
                Math.Max(
                    0m,
                    scalingCoefficientMultiplier
                );
        }

        return Math.Max(
            0m,
            rolledValue
        );
    }

    private static decimal GetScalingCoefficientMultiplier(
        SimulationContext context,
        AbilityDefinition ability,
        AbilityEffectDefinition effect,
        Guid? abilityExecutionId,
        CombatEffectDeliveryType deliveryType)
    {
        if (!string.Equals(
                effect.ScalingCoefficientMode,
                AbilityEffectScalingCoefficientModes.TotalAcrossOccurrences,
                StringComparison.OrdinalIgnoreCase))
        {
            return 1m;
        }

        var occurrenceCount =
            deliveryType switch
            {
                CombatEffectDeliveryType.Periodic =>
                    PeriodicEffectScheduler.GetScheduledTickCount(
                        effect.DurationSeconds ?? 0m,
                        effect.TickIntervalSeconds ?? 0m,
                        effect.IncludeExpirationBoundaryTick
                    ),

                CombatEffectDeliveryType.ChannelTick =>
                    GetChannelTickCount(
                        context,
                        ability,
                        abilityExecutionId
                    ),

                _ => 1
            };

        if (occurrenceCount <= 1)
        {
            return 1m;
        }

        return
            1m /
            occurrenceCount;
    }

    private static int GetChannelTickCount(
        SimulationContext context,
        AbilityDefinition ability,
        Guid? abilityExecutionId)
    {
        var duration =
            Math.Max(
                0m,
                ability.ChannelDurationSeconds
            );

        var tickInterval =
            Math.Max(
                0m,
                ability.ChannelTickIntervalSeconds
            );

        if (
            abilityExecutionId.HasValue &&
            context.GetAbilityExecution(
                abilityExecutionId.Value) is
                    { } execution)
        {
            duration =
                Math.Max(
                    0m,
                    execution.Timing.ChannelDurationSeconds
                );

            tickInterval =
                Math.Max(
                    0m,
                    execution.Timing.ChannelTickIntervalSeconds
                );
        }

        if (
            duration <= 0m ||
            tickInterval <= 0m)
        {
            return 0;
        }

        return Math.Max(
            0,
            (int)Math.Floor(
                duration /
                tickInterval
            )
        );
    }

    private static decimal GetResourceCost(
        AbilityResourceCost resourceCost,
        ResourceState resource)
    {
        if (!resourceCost.IsPercentOfMaximum)
        {
            return Math.Max(
                0m,
                resourceCost.Amount
            );
        }

        return Math.Max(
            0m,
            resource.Maximum *
            resourceCost.Amount /
            100m
        );
    }

    private static SimulationActorState?
        GetSourceActor(
            SimulationContext context,
            CombatEvent combatEvent)
    {
        if (string.IsNullOrWhiteSpace(
                combatEvent.SourceActorKey))
        {
            return null;
        }

        return context.GetActor(
            combatEvent.SourceActorKey
        );
    }

    private static SimulationActorState?
        GetTargetActor(
            SimulationContext context,
            CombatEvent combatEvent)
    {
        if (string.IsNullOrWhiteSpace(
                combatEvent.TargetActorKey))
        {
            return null;
        }

        return context.GetActor(
            combatEvent.TargetActorKey
        );
    }
}
