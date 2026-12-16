using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

// Wrack adds full ticks halfway between the original ticks. It never resets
// the DoT clock. The scheduled tick needs both the original aura and channel.
internal sealed class WarlockWrackProcessor(WarlockSimRequest request, AbilityExecutor executor,
    SimulationActorState owner) : ICombatEventProcessor
{
    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (ev.AbilityKey != "wrack" || ev.SourceActorKey != owner.Key) return;
        if (ev.Type == CombatEventType.Damage && ev.IsChannelTick &&
            request.RotationPolicy == "adaptive" &&
            request.CustomPriority.Count == 0 && request.PriorityConditions.Count == 0 &&
            owner.CurrentCastExecutionId == ev.AbilityExecutionId &&
            owner.GlobalCooldownReadyAtSeconds <= ev.TimeSeconds && owner.CastReadyAtSeconds > ev.TimeSeconds &&
            ev.TargetActorKey == context.DefaultBossKey && context.GetActor(context.DefaultBossKey) is { } boss &&
            (WaveReady(ev.TimeSeconds) || request.ClipWrackForDots &&
                NeedsRefresh(boss, ev.TimeSeconds, (context.DefaultBossEnd ?? request.DurationSeconds) - ev.TimeSeconds)))
        {
            if (executor.TryCancelCurrentCast(context, owner.Key))
                owner.RegisterActionStarted(ev.TimeSeconds, 0m, Math.Max(0m, owner.GlobalCooldownReadyAtSeconds - ev.TimeSeconds));
            return;
        }
        if (ev.Type != CombatEventType.AbilityChannelStarted ||
            ev.AbilityExecutionId is not Guid channel || ev.TargetActorKey is not string key ||
            context.GetActor(key) is not { } target ||
            context.GetAbilityExecution(channel)?.ChannelEndsAtSeconds is not decimal end) return;

        if ((decimal)context.Random.NextDouble() * 100m >= WarlockSimRunner.SpellHit(request, owner))
        {
            if (executor.TryCancelCurrentCast(context, owner.Key))
                owner.RegisterActionStarted(ev.TimeSeconds, 0m, Math.Max(0m, owner.GlobalCooldownReadyAtSeconds - ev.TimeSeconds));
            context.EmitEvent(new CombatEvent {
                Type = CombatEventType.Damage, TimeSeconds = ev.TimeSeconds, SourceActorKey = owner.Key,
                TargetActorKey = key, AbilityKey = "wrack", AbilityExecutionId = channel,
                EffectKey = "wrack-application", ResultKey = "miss", Amount = 0m, SchoolKey = "shadow"
            });
            return;
        }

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

    private bool CanPay(string key) => owner.Abilities.TryGetValue(key, out var spell) &&
        spell.Definition.ResourceCosts.All(c => owner.Resources[c.ResourceKey].Current >= c.Amount);

    private bool WaveReady(decimal now)
    {
        if (request.SoloEncounter is not { Enabled: true } script) return false;
        var wave = WarlockWaveRotation.ActivePack(script.AddWindows, now);
        return wave?.WarlockAoe is "rain-of-fire" or "hellfire" && CanPay(wave.WarlockAoe) &&
            now + owner.InputDelaySeconds + owner.Abilities[wave.WarlockAoe].Definition.ChannelDurationSeconds
                <= wave.DespawnTimeSeconds;
    }

    private bool NeedsRefresh(SimulationActorState target, decimal now, decimal remaining)
    {
        bool Active(string key) => target.ActiveAuras.Any(a => a.SourceActorKey == owner.Key &&
            a.Definition.Key == key && a.IsActiveAt(now));
        bool Ready(string key) => !Active(key) && CanPay(key);
        return remaining >= 7m && request.UseCorruption && Ready("corruption") ||
            remaining >= 12m && request.UseBaneOfAgony && !Active("bane-of-doom") &&
                !Active("bane-of-havoc") && Ready("bane-of-agony") ||
            remaining >= 9m && request.UseSiphonLife && request.Talents.Rank("siphon-life") > 0 &&
                Ready("siphon-life");
    }
}
