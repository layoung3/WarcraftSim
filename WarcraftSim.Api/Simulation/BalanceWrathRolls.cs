using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

/// <summary>Wrath VIII travels at 20 yards/s. WoWSims grants Eclipse on
/// the launch hit roll and triggers Nature's Grace and Omen on impact.</summary>
internal sealed class BalanceWrathRolls(ICombatRollResolver inner) : ICombatRollResolver, ICombatEventProcessor
{
    private readonly Dictionary<Guid, CombatRollResult> _inFlight = [];
    private CombatRollResult? _impact;

    public bool Launch(SimulationContext context, SimulationActorState druid, CombatEvent cast)
    {
        if (cast.AbilityExecutionId is not Guid id || context.GetActor(cast.TargetActorKey!) is not { } target)
            return false;
        var wrath = druid.Abilities["wrath"].Definition;
        var roll = inner.Resolve(context, druid, target, wrath, wrath.Effects[0]);
        _inFlight[id] = roll;
        return roll.Landed;
    }

    public void Process(SimulationContext context, CombatEvent ev)
    {
        _impact = null;
        if (ev.Type == CombatEventType.AbilityEffectImpact && ev.AbilityKey == "wrath" &&
            ev.AbilityExecutionId is Guid id)
            _inFlight.Remove(id, out _impact);
    }

    public CombatRollResult Resolve(SimulationContext context, SimulationActorState source,
        SimulationActorState target, AbilityDefinition ability, AbilityEffectDefinition effect) =>
        Resolve(context, source, target, ability, effect, CombatEffectDeliveryType.Direct);

    public CombatRollResult Resolve(SimulationContext context, SimulationActorState source,
        SimulationActorState target, AbilityDefinition ability, AbilityEffectDefinition effect,
        CombatEffectDeliveryType delivery) =>
        effect.Key == "wrath-impact" && _impact is not null ? _impact :
            inner.Resolve(context, source, target, ability, effect, delivery);
}
