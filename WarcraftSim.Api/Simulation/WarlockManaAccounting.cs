using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

// Track actual discrete resource changes even when timeline capture is disabled.
// Continuous regeneration and stat-cap adjustments stay outside these totals.
internal sealed class WarlockManaAccounting : ICombatEventProcessor
{
    public decimal Spent { get; private set; }
    public decimal LifeTap { get; private set; }
    public decimal Wisdom { get; private set; }
    public decimal OtherGains { get; private set; }

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (ev.Type != CombatEventType.ResourceChanged || ev.ResourceKey != "mana" ||
            ev.TargetActorKey != "warlock" || ev.Amount is not decimal amount) return;
        if (amount < 0m) Spent -= amount;
        else if (ev.AbilityKey == "life-tap") LifeTap += amount;
        else if (ev.AbilityKey == "judgement-of-wisdom") Wisdom += amount;
        else OtherGains += amount;
    }
}
