using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

public sealed record MageManaReturn(decimal AtSeconds, string Source, decimal Amount);

// Snapshot replay only. Periodic support arrives in discrete ticks so it can
// change when full-value mana items become eligible. Never grant a tick twice.
internal sealed class MageRaidMana(MageSimRequest request, SimulationActorState mage) : ICombatEventProcessor
{
    private const string Tick = "mage-external-mana";
    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (ev.Type == CombatEventType.SimulationStarted)
        {
            if (request.RaidManaReturns is null or { Count: > 5000 })
                throw new ArgumentException("Invalid Mage mana timeline.");
            foreach (var gain in request.RaidManaReturns)
            {
                if (gain is null || gain.AtSeconds < 0 || gain.AtSeconds >= request.DurationSeconds ||
                    gain.Amount is <= 0 or > 1000 || gain.Source switch
                    {
                        "mana-spring" => false,
                        "blessing-of-wisdom" => request.ExternalModifiers.Buffs.Any(b =>
                            b.EndsWith("blessing-of-wisdom", StringComparison.OrdinalIgnoreCase)),
                        "judgement-of-wisdom" => request.ExternalModifiers.TargetDebuffs.Contains(
                            gain.Source, StringComparer.OrdinalIgnoreCase),
                        _ => true
                    })
                    throw new ArgumentException("Invalid or overlapping Mage mana source.");
                context.ScheduleEvent(new CombatEvent {
                    Type=CombatEventType.EquipmentEffectActivation, TimeSeconds=gain.AtSeconds,
                    EffectKey=Tick, AbilityKey=gain.Source, RawAmount=gain.Amount,
                    SourceActorKey=mage.Key, IsInternal=true
                });
            }
        }
        if (ev.Type != CombatEventType.EquipmentEffectActivation || ev.EffectKey != Tick) return;
        var pool=mage.Resources["mana"];
        pool.AdvanceTo(context.CurrentTimeSeconds);
        var restored=pool.Gain(ev.RawAmount!.Value);
        context.EmitEvent(new CombatEvent {
            Type=CombatEventType.ResourceChanged, TimeSeconds=context.CurrentTimeSeconds,
            SourceActorKey=mage.Key, TargetActorKey=mage.Key, AbilityKey=ev.AbilityKey,
            EffectKey=Tick, ResourceKey="mana", Amount=restored, ResourceTotalAfter=pool.Current
        });
    }
}
