using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Core.Simulation.Healing;

/// <summary>Critical-heal absorb proc, reusable as an opt-in talent adapter.</summary>
public sealed class DivineAegisProcessor : ICombatEventProcessor
{
    private readonly string _healerKey;
    private readonly decimal _healingFraction;
    private readonly AbsorbManager _absorbs;
    public DivineAegisProcessor(string healerKey, decimal healingFraction, AbsorbManager absorbs)
    {
        if (string.IsNullOrWhiteSpace(healerKey) || healingFraction is < 0m or > 1m)
            throw new ArgumentException("Invalid Divine Aegis configuration.");
        _healerKey = healerKey;
        _healingFraction = healingFraction;
        _absorbs = absorbs;
    }
    public void Process(SimulationContext context, CombatEvent e)
    {
        // Forever's October 26 Discipline tooltip explicitly limits this
        // absorb to NON-PERIODIC critical heals. Channel ticks are distinct
        // from aura-driven periodic effects and remain eligible.
        if (e.Type != CombatEventType.Healing || !e.IsCritical ||
            e.EffectDeliveryType == CombatEffectDeliveryType.Periodic ||
            !string.Equals(e.SourceActorKey, _healerKey, StringComparison.OrdinalIgnoreCase) ||
            e.RawAmount.GetValueOrDefault() <= 0m ||
            string.IsNullOrWhiteSpace(e.TargetActorKey)) return;
        var target = context.GetActor(e.TargetActorKey);
        if (target is not { IsAlive: true }) return;
        var healer = context.GetActor(_healerKey);
        if (healer is null || _healingFraction == 0m) return;
        // 431622 effect 2 caps the unspent shield at 20 per caster level.
        // Only the increase counts as shielding. At cap refresh expiry with no gain.
        var active = target.ActiveAbsorbs.FirstOrDefault(a => a.AbsorbKey == "divine-aegis" &&
            string.Equals(a.SourceActorKey, _healerKey, StringComparison.OrdinalIgnoreCase) &&
            a.IsActiveAt(context.CurrentTimeSeconds));
        var remaining = active?.RemainingAmount ?? 0m;
        var gain = Math.Min(e.RawAmount!.Value * _healingFraction, 20m * healer.Level - remaining);
        if (active is null)
            _absorbs.ApplyAbsorb(context, target, "divine-aegis", "Divine Aegis",
                gain, 12m, AbsorbStackingMode.Refresh, 1, _healerKey, "divine-aegis", "divine-aegis-absorb");
        else
        {
            _absorbs.ApplyAbsorb(context, target, "divine-aegis", "Divine Aegis",
                gain > 0m ? gain : remaining, 12m, AbsorbStackingMode.Stack,
                gain > 0m ? 2 : 1, _healerKey, "divine-aegis", "divine-aegis-absorb");
            // Merge the incremental application into a single consumable pool.
            active.Stacks = 1;
            active.MaximumAmount = active.RemainingAmount;
        }
    }
}
