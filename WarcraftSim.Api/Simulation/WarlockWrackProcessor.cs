using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

// Wrack adds full ticks halfway between the original ticks. It never resets
// the DoT clock. The scheduled tick needs both the original aura and channel.
internal sealed class WarlockWrackProcessor : ICombatEventProcessor
{
    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (ev.Type != CombatEventType.AbilityChannelStarted || ev.AbilityKey != "wrack" ||
            ev.AbilityExecutionId is not Guid channel || ev.TargetActorKey is not string key ||
            context.GetActor(key) is not { } target ||
            context.GetAbilityExecution(channel)?.ChannelEndsAtSeconds is not decimal end) return;

        foreach (var aura in target.ActiveAuras)
        {
            if (aura.SourceActorKey != ev.SourceActorKey ||
                aura.AbilityKey is not ("corruption" or "bane-of-agony" or "siphon-life") ||
                aura.Definition.PeriodicTickIntervalSeconds is not decimal period || period <= 0) continue;
            for (var at = aura.AppliedAtSeconds + period / 2; at < Math.Min(end, aura.ExpiresAtSeconds); at += period)
            {
                if (at < ev.TimeSeconds) continue;
                context.ScheduleEvent(new CombatEvent {
                    Type = CombatEventType.PeriodicTick, TimeSeconds = at, IsInternal = true,
                    SourceActorKey = aura.SourceActorKey, TargetActorKey = key,
                    AbilityKey = aura.AbilityKey, EffectKey = aura.EffectKey, SchoolKey = "shadow",
                    AbilityExecutionId = aura.PeriodicExecutionId, RequiredChannelExecutionId = channel,
                    AuraInstanceId = aura.InstanceId, EffectDeliveryType = CombatEffectDeliveryType.Periodic
                });
            }
        }
    }
}
