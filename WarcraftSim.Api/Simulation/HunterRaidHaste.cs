using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

/// <summary>WoWSims Forever 6150 and 3045. Quick Shots refreshes on a new
/// proc even when active. Only subsequent Auto Shots take the new speed.
/// Hawks inherit ranged haste dynamically, including pending swings.</summary>
internal sealed class HunterRaidHaste(SimulationActorState owner, AuraManager auras,
    AutoAttackProcessor auto, int deadlyAspects) : ICombatEventProcessor
{
    private readonly HashSet<string> _active = [];
    public int DeadlyAspectsProcs { get; private set; }

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (ev.SourceActorKey != owner.Key) return;
        if (ev.Type == CombatEventType.Damage && ev.AbilityKey == "auto-shot" && deadlyAspects > 0 &&
            owner.ActiveAuras.Any(a => a.Definition.Key == "hunter-aspect-hawk" && a.IsActiveAt(ev.TimeSeconds)) &&
            (decimal)context.Random.NextDouble() < .02m * deadlyAspects)
        {
            DeadlyAspectsProcs++;
            auras.ApplyAura(context, owner, new AuraDefinition
            {
                Key = "deadly-aspects", Name = "Quick Shots", DurationSeconds = 12m
            }, owner.Key, "deadly-aspects", "hunter-auto-haste");
        }
        if (ev.TargetActorKey != owner.Key || ev.AbilityKey is not ("rapid-fire" or "deadly-aspects") ||
            ev.Type is not (CombatEventType.AuraApplied or CombatEventType.AuraRemoved)) return;
        var applying = ev.Type == CombatEventType.AuraApplied;
        if (!(applying ? _active.Add(ev.AbilityKey) : _active.Remove(ev.AbilityKey))) return;
        var percent = ev.AbilityKey == "rapid-fire" ? 40m : 30m;
        HunterRaidTiming.ChangeHaste(owner, percent, applying);
        foreach (var hawk in context.Actors.Values.Where(a => a.Key.StartsWith("hawk-", StringComparison.Ordinal)))
        {
            var old = hawk.Stats.Get("haste-percent");
            HunterRaidTiming.ChangeHaste(hawk, percent, applying);
            auto.RescheduleForHasteChange(context, hawk.Key, old, hawk.Stats.Get("haste-percent"));
        }
    }
}
