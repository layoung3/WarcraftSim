using WarcraftSim.Core.Encounters;
using WarcraftSim.Core.Rotations;

namespace WarcraftSim.Core.Simulation.Engine;

public static class RotationConditionEvaluator
{
    /// <summary>
    /// A row's mandatory predicates are ANDed; when alternatives exist, one
    /// full AND group must also match. Every predicate uses the same engine
    /// clock, actor resources, live auras, cooldowns and scripted target state.
    /// </summary>
    public static bool AreSatisfiedForEntry(
        SimulationContext context,SimulationActorState source,
        SimulationActorState target,RotationEntry entry)
    {
        var local = context.CleaveGroups != null && source.Abilities.TryGetValue(entry.AbilityKey, out var spell) &&
            spell.Definition.Effects.Any(effect => effect.MaxTargets > 1 && effect.TargetType == Abilities.AbilityTargetTypes.Enemy);
        if(!AreSatisfied(context,source,target,entry.Conditions,local))return false;
        return entry.AlternativeConditionGroups.Count==0 ||
               entry.AlternativeConditionGroups.Any(group=>
                   AreSatisfied(context,source,target,group,local));
    }

    public static decimal? GetNextKnownEvaluationTimeForEntry(
        SimulationContext context,SimulationActorState source,
        SimulationActorState target,RotationEntry entry)
    {
        var candidates=new List<decimal?>();
        candidates.Add(GetNextKnownEvaluationTime(context,source,target,entry.Conditions));
        foreach(var alternative in entry.AlternativeConditionGroups)
            candidates.Add(GetNextKnownEvaluationTime(context,source,target,alternative));
        return candidates.Where(t=>t.HasValue&&t.Value>context.CurrentTimeSeconds)
            .Select(t=>t!.Value).DefaultIfEmpty().Min() is var min && min>0m
                ? min : null;
    }

    public static bool AreSatisfied(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        IReadOnlyList<RotationConditionDefinition> conditions, bool local = false)
    {
        foreach (var condition in conditions)
        {
            if (!IsSatisfied(
                    context,
                    source,
                    target,
                    condition, local))
            {
                return false;
            }
        }

        return true;
    }

    public static decimal? GetNextKnownEvaluationTime(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        IReadOnlyList<RotationConditionDefinition> conditions)
    {
        decimal? nextTime = null;

        foreach (var condition in conditions)
        {
            var candidate =
                GetNextKnownEvaluationTime(
                    context,
                    source,
                    target,
                    condition
                );

            if (
                candidate.HasValue &&
                candidate.Value >
                context.CurrentTimeSeconds
            )
            {
                nextTime =
                    !nextTime.HasValue
                        ? candidate.Value
                        : Math.Min(
                            nextTime.Value,
                            candidate.Value
                        );
            }
        }

        return nextTime;
    }

    private const decimal FutureEvaluationEpsilonSeconds =
        0.000001m;

    private static decimal? GetNextAbilityCooldownEvaluationTime(
        SimulationContext context,
        SimulationActorState source,
        string? abilityKey)
    {
        if (string.IsNullOrWhiteSpace(abilityKey) ||
            !source.Abilities.TryGetValue(abilityKey, out var state) ||
            state.IsReady(context.CurrentTimeSeconds))
            return null;

        var next = state.GetNextReadyTime(context.CurrentTimeSeconds);
        return next > context.CurrentTimeSeconds ? next : null;
    }

    private static decimal?
        GetNextKnownEvaluationTime(
            SimulationContext context,
            SimulationActorState source,
            SimulationActorState target,
            RotationConditionDefinition condition)
    {
        if (string.Equals(condition.ConditionType, RotationConditionTypes.CurrentTimeSeconds,
                StringComparison.OrdinalIgnoreCase) && condition.Value is decimal threshold)
        {
            // An idle rotation needs a wakeup even if no cast or aura expires at the
            // requested time. Only schedule a transition from false to true.
            var now = context.CurrentTimeSeconds;
            return condition.ComparisonOperator switch
            {
                RotationComparisonOperators.Equal or RotationComparisonOperators.GreaterThanOrEqual
                    when threshold > now => threshold,
                RotationComparisonOperators.GreaterThan when threshold >= now =>
                    threshold + FutureEvaluationEpsilonSeconds,
                RotationComparisonOperators.NotEqual when threshold == now =>
                    now + FutureEvaluationEpsilonSeconds,
                _ => null
            };
        }

        if (string.Equals(condition.ConditionType,
                RotationConditionTypes.SourceAbilityOnCooldown,
                StringComparison.OrdinalIgnoreCase) ||
            string.Equals(condition.ConditionType,
                RotationConditionTypes.SourceAbilityReady,
                StringComparison.OrdinalIgnoreCase))
            return GetNextAbilityCooldownEvaluationTime(context, source, condition.Key);

        if (string.Equals(condition.ConditionType,
                RotationConditionTypes.EncounterTimeRemainingSeconds,
                StringComparison.OrdinalIgnoreCase) &&
            condition.Value.HasValue &&
            condition.ComparisonOperator is RotationComparisonOperators.LessThanOrEqual or
                RotationComparisonOperators.LessThan)
        {
            var crossing=context.Options.DurationSeconds-condition.Value.Value;
            if(condition.ComparisonOperator==RotationComparisonOperators.LessThan)
                crossing+=FutureEvaluationEpsilonSeconds;
            return crossing>context.CurrentTimeSeconds ? crossing : null;
        }

        if (condition.ConditionType==RotationConditionTypes.SourceAbilityCooldownRemainingSeconds &&
            condition.Value.HasValue &&
            condition.ComparisonOperator is RotationComparisonOperators.LessThanOrEqual or
                RotationComparisonOperators.LessThan &&
            !string.IsNullOrWhiteSpace(condition.Key) &&
            source.Abilities.TryGetValue(condition.Key,out var cooldownState) &&
            !cooldownState.IsReady(context.CurrentTimeSeconds))
        {
            var crossing=cooldownState.GetNextReadyTime(context.CurrentTimeSeconds)-condition.Value.Value;
            if(condition.ComparisonOperator==RotationComparisonOperators.LessThan)
                crossing+=FutureEvaluationEpsilonSeconds;
            return crossing>context.CurrentTimeSeconds ? crossing : null;
        }

        if(condition.ConditionType is RotationConditionTypes.SourceAuraRemainingSeconds or
            RotationConditionTypes.TargetAuraRemainingSeconds &&
            condition.Value.HasValue &&
            condition.ComparisonOperator is RotationComparisonOperators.LessThanOrEqual or
                RotationComparisonOperators.LessThan)
        {
            var actor=condition.ConditionType==RotationConditionTypes.SourceAuraRemainingSeconds ? source:target;
            var expires=GetNextAuraEvaluationTime(context,actor,condition.Key,
                condition.RequireSourceOwnership ? source.Key:null);
            if(expires.HasValue)
            {
                var crossing=expires.Value-condition.Value.Value;
                if(condition.ComparisonOperator==RotationComparisonOperators.LessThan)
                    crossing+=FutureEvaluationEpsilonSeconds;
                return crossing>context.CurrentTimeSeconds?crossing:null;
            }
        }

        if (
            string.Equals(
                condition.ConditionType,
                RotationConditionTypes.SourceResourceCurrent,
                StringComparison.OrdinalIgnoreCase)
        )
        {
            return GetNextResourceEvaluationTime(
                context,
                source,
                condition,
                usePercent:
                    false
            );
        }

        if (
            string.Equals(
                condition.ConditionType,
                RotationConditionTypes.SourceResourcePercent,
                StringComparison.OrdinalIgnoreCase)
        )
        {
            return GetNextResourceEvaluationTime(
                context,
                source,
                condition,
                usePercent:
                    true
            );
        }

        if (
            string.Equals(
                condition.ConditionType,
                RotationConditionTypes.SourceAuraActive,
                StringComparison.OrdinalIgnoreCase) ||
            string.Equals(
                condition.ConditionType,
                RotationConditionTypes.SourceAuraMissing,
                StringComparison.OrdinalIgnoreCase)
        )
        {
            return GetNextAuraEvaluationTime(
                context,
                source,
                condition.Key
            );
        }

        if (
            string.Equals(
                condition.ConditionType,
                RotationConditionTypes.TargetAuraActive,
                StringComparison.OrdinalIgnoreCase) ||
            string.Equals(
                condition.ConditionType,
                RotationConditionTypes.TargetAuraMissing,
                StringComparison.OrdinalIgnoreCase)
        )
        {
            return GetNextAuraEvaluationTime(
                context,
                target,
                condition.Key,
                condition.RequireSourceOwnership ? source.Key : null
            );
        }

        if (
            string.Equals(
                condition.ConditionType,
                RotationConditionTypes.EncounterPhaseActive,
                StringComparison.OrdinalIgnoreCase) ||
            string.Equals(
                condition.ConditionType,
                RotationConditionTypes.EncounterPhaseInactive,
                StringComparison.OrdinalIgnoreCase)
        )
        {
            var phase =
                FindPhase(
                    context,
                    condition.Key
                );

            if (phase is null)
            {
                return null;
            }

            var candidates =
                new List<decimal>();

            if (
                phase.StartTimeSeconds >
                context.CurrentTimeSeconds
            )
            {
                candidates.Add(
                    phase.StartTimeSeconds
                );
            }

            if (
                phase.EndTimeSeconds.HasValue &&
                phase.EndTimeSeconds.Value >
                context.CurrentTimeSeconds
            )
            {
                candidates.Add(
                    phase.EndTimeSeconds.Value
                );
            }

            if (candidates.Count > 0)
            {
                return
                    candidates.Min();
            }
        }

        return null;
    }


    private static decimal? GetNextResourceEvaluationTime(
        SimulationContext context,
        SimulationActorState source,
        RotationConditionDefinition condition,
        bool usePercent)
    {
        if (
            string.IsNullOrWhiteSpace(
                condition.Key) ||
            !condition.Value.HasValue ||
            !source.Resources.TryGetValue(
                condition.Key,
                out var resource)
        )
        {
            return null;
        }

        resource.AdvanceTo(
            context.CurrentTimeSeconds
        );

        if (
            resource.RegenerationPerSecond <= 0m ||
            resource.Current >=
                resource.Maximum
        )
        {
            return null;
        }

        var currentValue =
            usePercent
                ? resource.Maximum <= 0m
                    ? 0m
                    : resource.Current /
                      resource.Maximum *
                      100m
                : resource.Current;

        var expectedValue =
            condition.Value.Value;

        if (Compare(
                currentValue,
                expectedValue,
                condition.ComparisonOperator))
        {
            return null;
        }

        var requiredResource =
            usePercent
                ? resource.Maximum *
                  expectedValue /
                  100m
                : expectedValue;

        switch (condition.ComparisonOperator)
        {
            case RotationComparisonOperators.GreaterThanOrEqual:
                return resource.GetTimeWhenAvailable(
                    requiredResource,
                    context.CurrentTimeSeconds
                );

            case RotationComparisonOperators.GreaterThan:
            {
                if (
                    requiredResource >=
                    resource.Maximum
                )
                {
                    return null;
                }

                var thresholdTime =
                    resource.GetTimeWhenAvailable(
                        requiredResource,
                        context.CurrentTimeSeconds
                    );

                return thresholdTime.HasValue
                    ? thresholdTime.Value +
                      FutureEvaluationEpsilonSeconds
                    : null;
            }

            case RotationComparisonOperators.Equal:
                if (
                    currentValue >
                        expectedValue ||
                    requiredResource < 0m ||
                    requiredResource >
                        resource.Maximum
                )
                {
                    return null;
                }

                return resource.GetTimeWhenAvailable(
                    requiredResource,
                    context.CurrentTimeSeconds
                );

            case RotationComparisonOperators.NotEqual:
                // If NotEqual is currently false, the resource is exactly
                // on the requested value. Positive regeneration makes the
                // condition true immediately after the current timestamp.
                return context.CurrentTimeSeconds +
                       FutureEvaluationEpsilonSeconds;

            default:
                // Passive regeneration only increases a resource, so a false
                // less-than condition cannot become true without some other
                // gameplay event changing the resource. ResourceChanged event
                // reactions handle those discrete changes.
                return null;
        }
    }

    private static decimal? GetNextAuraEvaluationTime(
        SimulationContext context,
        SimulationActorState actor,
        string? auraKey,
        string? sourceKey = null)
    {
        if (string.IsNullOrWhiteSpace(
                auraKey))
        {
            return null;
        }

        return actor.ActiveAuras
            .Where(
                aura =>
                    string.Equals(
                        aura.Definition.Key,
                        auraKey,
                        StringComparison.OrdinalIgnoreCase
                    ) &&
                    (sourceKey is null || string.Equals(aura.SourceActorKey,sourceKey,StringComparison.OrdinalIgnoreCase)) &&
                    aura.IsActiveAt(
                        context.CurrentTimeSeconds
                    ) &&
                    aura.ExpiresAtSeconds >
                        context.CurrentTimeSeconds
            )
            .Select(
                aura =>
                    (decimal?)aura.ExpiresAtSeconds
            )
            .Min();
    }

    private static bool IsSatisfied(
        SimulationContext context,
        SimulationActorState source,
        SimulationActorState target,
        RotationConditionDefinition condition, bool local)
    {
        switch (condition.ConditionType)
        {
            case RotationConditionTypes.CurrentTimeSeconds:
                return CompareRequiredValue(context.CurrentTimeSeconds,condition);

            case RotationConditionTypes.EncounterTimeRemainingSeconds:
                return CompareRequiredValue(Math.Max(0m,
                    context.Options.DurationSeconds-context.CurrentTimeSeconds),condition);

            case RotationConditionTypes.SourceAbilityReady:
                return !string.IsNullOrWhiteSpace(condition.Key) &&
                    source.Abilities.TryGetValue(condition.Key,out var readyAbility) &&
                    readyAbility.IsReady(context.CurrentTimeSeconds);

            case RotationConditionTypes.SourceAbilityCooldownRemainingSeconds:
                return !string.IsNullOrWhiteSpace(condition.Key) &&
                    source.Abilities.TryGetValue(condition.Key,out var cdAbility) &&
                    CompareRequiredValue(cdAbility.IsReady(context.CurrentTimeSeconds) ? 0m :
                        Math.Max(0m,cdAbility.GetNextReadyTime(context.CurrentTimeSeconds)-
                            context.CurrentTimeSeconds),condition);

            case RotationConditionTypes.SourceResourceDeficit:
                return !string.IsNullOrWhiteSpace(condition.Key) &&
                    source.Resources.TryGetValue(condition.Key,out var deficitResource) &&
                    CompareRequiredValue(Math.Max(0m,deficitResource.Maximum-
                        deficitResource.Current),condition);

            case RotationConditionTypes.SourceAuraRemainingSeconds:
                return CompareRequiredValue(AuraRemaining(context,source,condition.Key,
                    condition.RequireSourceOwnership ? source.Key:null),condition);

            case RotationConditionTypes.TargetAuraRemainingSeconds:
                return CompareRequiredValue(AuraRemaining(context,target,condition.Key,
                    condition.RequireSourceOwnership ? source.Key:null),condition);

            case RotationConditionTypes.TargetAuraStackCount:
                return CompareRequiredValue(AuraStacks(context,target,condition.Key,
                    condition.RequireSourceOwnership ? source.Key:null),condition);

            case RotationConditionTypes.ActiveEnemyCount:
                return CompareRequiredValue(context.Actors.Values.Count(actor =>
                    actor.IsAlive && (!local || context.InSameCleaveGroup(target, actor)) && !string.Equals(actor.TeamKey, source.TeamKey,
                        StringComparison.OrdinalIgnoreCase)), condition);

            case RotationConditionTypes.SourceHealthPercent:
                return CompareRequiredValue(
                    context.GetHealthPercentForConditions(source),
                    condition
                );

            case RotationConditionTypes.TargetHealthPercent:
                return CompareRequiredValue(
                    context.GetHealthPercentForConditions(target),
                    condition
                );

            case RotationConditionTypes.SourceStatValue:
                return !string.IsNullOrWhiteSpace(condition.Key) &&
                    CompareRequiredValue(source.Stats.Get(condition.Key), condition);

            case RotationConditionTypes.SourceAbilityOnCooldown:
                return !string.IsNullOrWhiteSpace(condition.Key) &&
                    source.Abilities.TryGetValue(condition.Key, out var ability) &&
                    !ability.IsReady(context.CurrentTimeSeconds);

            case RotationConditionTypes.SourceResourceCurrent:
                return CompareResource(
                    context,
                    source,
                    condition,
                    usePercent: false
                );

            case RotationConditionTypes.SourceResourcePercent:
                return CompareResource(
                    context,
                    source,
                    condition,
                    usePercent: true
                );

            case RotationConditionTypes.SourceAuraActive:
                return HasActiveAura(
                    context,
                    source,
                    condition.Key
                );

            case RotationConditionTypes.SourceAuraMissing:
                return !HasActiveAura(
                    context,
                    source,
                    condition.Key
                );

            case RotationConditionTypes.TargetAuraActive:
                return HasActiveAura(
                    context,
                    target,
                    condition.Key,
                    condition.RequireSourceOwnership ? source.Key : null
                );

            case RotationConditionTypes.TargetAuraMissing:
                return !HasActiveAura(
                    context,
                    target,
                    condition.Key,
                    condition.RequireSourceOwnership ? source.Key : null
                );

            case RotationConditionTypes.EncounterPhaseActive:
                return IsEncounterPhaseActive(
                    context,
                    condition.Key
                );

            case RotationConditionTypes.EncounterPhaseInactive:
                return !IsEncounterPhaseActive(
                    context,
                    condition.Key
                );

            default:
                return false;
        }
    }

    private static decimal AuraRemaining(SimulationContext ctx,
        SimulationActorState actor,string? key,string? owner)
    {
        if(string.IsNullOrWhiteSpace(key))return 0m;
        return actor.ActiveAuras.Where(a=>a.Definition.Key.Equals(key,
            StringComparison.OrdinalIgnoreCase) &&
            (owner is null || string.Equals(a.SourceActorKey,owner,
                StringComparison.OrdinalIgnoreCase)) &&
            a.IsActiveAt(ctx.CurrentTimeSeconds))
            .Select(a=>Math.Max(0m,a.ExpiresAtSeconds-ctx.CurrentTimeSeconds))
            .DefaultIfEmpty(0m).Max();
    }

    private static decimal AuraStacks(SimulationContext ctx,
        SimulationActorState actor,string? key,string? owner)
    {
        if(string.IsNullOrWhiteSpace(key))return 0m;
        return actor.ActiveAuras.Where(a=>a.Definition.Key.Equals(key,
            StringComparison.OrdinalIgnoreCase) &&
            (owner is null || string.Equals(a.SourceActorKey,owner,
                StringComparison.OrdinalIgnoreCase)) &&
            a.IsActiveAt(ctx.CurrentTimeSeconds))
            .Select(a=>(decimal)a.Stacks).DefaultIfEmpty(0m).Max();
    }

    private static bool CompareResource(
        SimulationContext context,
        SimulationActorState actor,
        RotationConditionDefinition condition,
        bool usePercent)
    {
        if (
            string.IsNullOrWhiteSpace(
                condition.Key) ||
            !condition.Value.HasValue ||
            !actor.Resources.TryGetValue(
                condition.Key,
                out var resource)
        )
        {
            return false;
        }

        resource.AdvanceTo(
            context.CurrentTimeSeconds
        );

        var value =
            usePercent
                ? resource.Maximum <= 0m
                    ? 0m
                    : resource.Current /
                      resource.Maximum *
                      100m
                : resource.Current;

        return Compare(
            value,
            condition.Value.Value,
            condition.ComparisonOperator
        );
    }

    private static bool CompareRequiredValue(
        decimal actualValue,
        RotationConditionDefinition condition)
    {
        if (!condition.Value.HasValue)
        {
            return false;
        }

        return Compare(
            actualValue,
            condition.Value.Value,
            condition.ComparisonOperator
        );
    }

    private static bool Compare(
        decimal actualValue,
        decimal expectedValue,
        string comparisonOperator)
    {
        return comparisonOperator switch
        {
            RotationComparisonOperators.LessThan =>
                actualValue < expectedValue,

            RotationComparisonOperators.LessThanOrEqual =>
                actualValue <= expectedValue,

            RotationComparisonOperators.Equal =>
                actualValue == expectedValue,

            RotationComparisonOperators.NotEqual =>
                actualValue != expectedValue,

            RotationComparisonOperators.GreaterThanOrEqual =>
                actualValue >= expectedValue,

            RotationComparisonOperators.GreaterThan =>
                actualValue > expectedValue,

            _ => false
        };
    }

    private static bool HasActiveAura(
        SimulationContext context,
        SimulationActorState actor,
        string? auraKey,
        string? sourceKey = null)
    {
        if (string.IsNullOrWhiteSpace(
                auraKey))
        {
            return false;
        }

        return actor.ActiveAuras.Any(
            aura =>
                string.Equals(
                    aura.Definition.Key,
                    auraKey,
                    StringComparison.OrdinalIgnoreCase
                ) &&
                (sourceKey is null || string.Equals(aura.SourceActorKey,sourceKey,StringComparison.OrdinalIgnoreCase)) &&
                aura.IsActiveAt(
                    context.CurrentTimeSeconds
                )
        );
    }

    private static bool IsEncounterPhaseActive(
        SimulationContext context,
        string? phaseKey)
    {
        var phase =
            FindPhase(
                context,
                phaseKey
            );

        return
            phase is not null &&
            phase.IsActiveAt(
                context.CurrentTimeSeconds
            );
    }

    private static EncounterPhaseDefinition?
        FindPhase(
            SimulationContext context,
            string? phaseKey)
    {
        if (
            context.Encounter is null ||
            string.IsNullOrWhiteSpace(
                phaseKey)
        )
        {
            return null;
        }

        return context.Encounter.Phases
            .FirstOrDefault(
                phase =>
                    string.Equals(
                        phase.Key,
                        phaseKey,
                        StringComparison.OrdinalIgnoreCase
                    )
            );
    }
}
