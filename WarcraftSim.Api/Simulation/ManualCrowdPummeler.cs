using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

/// <summary>Optional single use of item 9449, spell 13494. Apply 50% melee haste
/// for 30 seconds without changing base weapon damage or spell timing.</summary>
internal sealed class ManualCrowdPummeler : IAutoAttackTimingProvider, ICombatEventProcessor
{
    private const string Effect = "manual-crowd-pummeler";
    private readonly IAutoAttackTimingProvider _timing;
    private bool _active;
    public AutoAttackProcessor Attacks { get; }

    public ManualCrowdPummeler(AbilityExecutor executor, IAutoAttackTimingProvider timing)
    {
        _timing = timing;
        Attacks = new AutoAttackProcessor(executor, this);
    }

    public static void Validate(decimal? start, decimal duration, bool raid)
    {
        if (start is decimal at && (!raid || at < 0m || at >= duration))
            throw new ArgumentException("Manual Crowd Pummeler requires an activation time inside a raid run.");
    }

    public void Schedule(SimulationContext context, string actor, decimal? start)
    {
        if (start is not decimal at) return;
        foreach (var time in new[] { at, at + 30m })
            if (time < context.Options.DurationSeconds)
                context.ScheduleEvent(new CombatEvent
                {
                    Type = CombatEventType.EquipmentEffectActivation,
                    TimeSeconds = time, SourceActorKey = actor, EffectKey = Effect,
                    Description = time == at ? "Manual Crowd Pummeler active" : "Manual Crowd Pummeler expired"
                });
    }

    public AutoAttackTimingSnapshot Resolve(SimulationContext context, SimulationActorState source,
        AutoAttackDefinition definition)
    {
        var normal = _timing.Resolve(context, source, definition);
        return !_active ? normal : new() { SwingIntervalSeconds = normal.SwingIntervalSeconds / 1.5m };
    }

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (ev.Type != CombatEventType.EquipmentEffectActivation || ev.EffectKey != Effect) return;
        _active = !_active;
        Attacks.RescheduleForHasteChange(context, ev.SourceActorKey!, _active ? 0m : 50m, _active ? 50m : 0m);
    }
}
