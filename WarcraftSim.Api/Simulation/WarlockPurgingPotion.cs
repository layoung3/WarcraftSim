using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

internal sealed class WarlockPurgingPotion(SimulationActorState owner, decimal expiresAt) : ICombatEventProcessor
{
    private const string Key = "elemental-purging";

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (ev.Type == CombatEventType.SimulationStarted)
        {
            owner.Stats.Add("spell-power", 105m);
            context.ScheduleEvent(new CombatEvent {
                Type = CombatEventType.AuraRemoved, TimeSeconds = expiresAt,
                SourceActorKey = owner.Key, TargetActorKey = owner.Key, AbilityKey = Key
            });
        }
        else if (ev.Type == CombatEventType.AuraRemoved && ev.AbilityKey == Key)
            owner.Stats.Add("spell-power", -105m);
    }
}
