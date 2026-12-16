using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

// EV-0149 and the WoWSims Forever 8217 enchant entry. The fixed 8% roll is
// provisional. The server's crit-dependent curve is unknown.
internal sealed class MageRevelation(SimulationActorState mage, AuraManager auras, bool equipped)
    : ICombatEventProcessor
{
    public const int EnchantId = 1248805;
    private const string Aura = "mage-revelation";
    private readonly HashSet<Guid> _chargedCasts = [];
    private readonly HashSet<(Guid,decimal)> _chargedTicks = [];
    private readonly HashSet<(Guid,decimal)> _rolls = [];
    public int Procs { get; private set; }
    public int Spent { get; private set; }
    public int Rolls { get; private set; }

    public bool GuaranteesCrit(SimulationContext context, CombatEffectDeliveryType delivery,
        AbilityEffectDefinition effect) =>
        equipped && effect.EffectType == AbilityEffectTypes.DirectDamage &&
        context.CurrentResolvingAbilityExecutionId is Guid id &&
        (delivery == CombatEffectDeliveryType.ChannelTick
            ? _chargedTicks.Contains((id,context.CurrentTimeSeconds))
            : delivery == CombatEffectDeliveryType.Direct && _chargedCasts.Contains(id));

    // Runs before AbilityExecutor. Reserve the charge for one launch, including
    // all its targets, so a projectile in flight cannot claim a later proc.
    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (!equipped || ev.SourceActorKey != mage.Key || ev.AbilityExecutionId is not Guid id ||
            ev.AbilityKey is not { } key || !mage.Abilities.TryGetValue(key,out var state) ||
            state.Definition.ClassKey != "mage") return;
        if (ev.Type == CombatEventType.Damage)
        {
            if (ev.IsPeriodic || ev.Amount is not > 0m ||
                !_rolls.Add((id,context.CurrentTimeSeconds)) || ev.ResultKey != "hit") return;
            Rolls++;
            if (context.Random.NextDouble() >= .08) return;
            Procs++;
            auras.ApplyAura(context,mage,new AuraDefinition {
                Key=Aura, Name="Revelation", DurationSeconds=15m
            },mage.Key,key,Aura);
            return;
        }

        var tick = ev.Type == CombatEventType.AbilityChannelTick;
        if ((!tick && ev.Type != CombatEventType.AbilityCastCompleted) ||
            context.GetAbilityExecution(id) is not { IsCancelled:false } execution ||
            (tick && !execution.IsChanneling) ||
            !mage.ActiveAuras.Any(a=>a.Definition.Key==Aura && a.IsActiveAt(context.CurrentTimeSeconds)) ||
            !state.Definition.Effects.Any(e=>e.EffectType==AbilityEffectTypes.DirectDamage &&
                e.CanCrit && e.ApplyOnChannelTick==tick)) return;
        if (tick) _chargedTicks.Add((id,context.CurrentTimeSeconds));
        else _chargedCasts.Add(id);
        Spent++;
        auras.RemoveAuras(context,mage,Aura,mage.Key,"Revelation spent on "+key);
    }
}
