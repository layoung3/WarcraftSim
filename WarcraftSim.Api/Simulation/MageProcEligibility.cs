using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

internal static class MageProcEligibility
{
    // Each talent decides whether periodic hits, channel ticks and multiple targets count.
    public static bool IsLandedDamage(CombatEvent ev, SimulationActorState mage) =>
        ev.Type == CombatEventType.Damage &&
        ev.SourceActorKey == mage.Key &&
        ev.ResultKey is "hit" or "critical" &&
        ev.Amount is > 0m;

    // Impact and Ignite exclude Fire damage from items, periodic effects and channel ticks.
    public static bool IsDirectFireSpell(CombatEvent ev) =>
        !ev.IsPeriodic && !ev.IsChannelTick &&
        ev.AbilityKey is "fireball" or "fire-blast" or "scorch" or "pyroblast" or
            "frostfire-bolt" or "flamestrike" or "blast-wave";
}
