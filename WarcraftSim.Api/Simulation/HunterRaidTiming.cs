using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Combat;

namespace WarcraftSim.Api.Simulation;

/// <summary>WoWSims hasteRangedCast shortens ranged casts, preserving the shot GCD.</summary>
internal sealed class HunterRaidTiming : IAbilityTimingProvider, ICombatEventProcessor
{
    public const string QuiverHaste = "hunter-quiver-haste-percent";
    public static HunterRaidTiming Instance { get; } = new();

    public AbilityTimingSnapshot Resolve(SimulationContext context, SimulationActorState source, AbilityDefinition ability)
    {
        var timing = BaseAbilityTimingProvider.Instance.Resolve(context, source, ability);
        if (ability.Key is not ("aimed-shot" or "multi-shot" or "sniper-shot")) return timing;
        var haste = Math.Max(0m, source.Stats.Get(ForeverCombatStatKeys.HastePercent));
        return new AbilityTimingSnapshot
        {
            CastTimeSeconds = timing.CastTimeSeconds / (1m + haste / 100m) / (1m + source.Stats.Get(QuiverHaste) / 100m),
            GlobalCooldownSeconds = timing.GlobalCooldownSeconds,
            ChannelDurationSeconds = timing.ChannelDurationSeconds,
            ChannelTickIntervalSeconds = timing.ChannelTickIntervalSeconds
        };
    }

    public void Process(SimulationContext context, CombatEvent ev)
    {
        // Core reserves the shared group on cast start. For these two shots the
        // actual lockout follows the completed cast, including ranged haste.
        if (ev.Type != CombatEventType.AbilityCastCompleted || ev.SourceActorKey != "hunter" ||
            ev.AbilityKey is not ("aimed-shot" or "multi-shot")) return;
        var hunter = context.GetActor("hunter")!;
        var shot = hunter.Abilities[ev.AbilityKey].Definition;
        hunter.StartSharedCooldown(shot.SharedCooldownGroupKey, ev.TimeSeconds, shot.SharedCooldownSeconds);
    }

    public static void ChangeHaste(SimulationActorState actor, decimal percentage, bool applying)
    {
        var speed = 100m + actor.Stats.Get(ForeverCombatStatKeys.HastePercent);
        var factor = 1m + percentage / 100m;
        actor.Stats.Set(ForeverCombatStatKeys.HastePercent, (applying ? speed * factor : speed / factor) - 100m);
    }

    // The matched profiles cast rank IV (14325) 22s before combat, then refill.
    public static void ApplyMark(SimulationContext started, AuraManager aura,
        SimulationActorState hunter, SimulationActorState boss) =>
        aura.ApplyAura(started, boss, new AuraDefinition
        {
            Key = "hunters-mark", Name = "Hunter's Mark", DurationSeconds = 120m - 22m
        }, hunter.Key, "hunters-mark", "precast-mark");
}

/// <summary>Target bonus for the single-boss ranged profile. Exclude it from pet AP inheritance.</summary>
internal sealed class HunterRaidMark(SimulationActorState hunter, bool rangedPrimary = true) : ICombatEventProcessor
{
    private bool _active;

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (ev.AbilityKey != "hunters-mark" || ev.SourceActorKey != hunter.Key ||
            ev.TargetActorKey != "target" || ev.Type is not (CombatEventType.AuraApplied or CombatEventType.AuraRemoved))
            return;
        var applying = ev.Type == CombatEventType.AuraApplied;
        if (_active == applying) return;
        _active = applying;
        var delta = applying ? 90m : -90m;
        hunter.Stats.Add(rangedPrimary ? "attack-power" : "hunter-ranged-attack-power", delta);
        hunter.Stats.Add(HunterAspectProcessor.OwnerOnlyRangedAttackPower, delta);
    }
}
