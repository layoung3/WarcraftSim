using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

// EV-0149 and the WoWSims Forever 8217 enchant entry. The class-average roll is
// provisional. The server's crit-dependent curve is unknown.
internal sealed class CasterRevelation(SimulationActorState owner, AuraManager auras, bool equipped)
    : ICombatEventProcessor
{
    public const int EnchantId = 1248805;
    private string Aura => owner.Key + "-revelation";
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
        if (!equipped || ev.SourceActorKey != owner.Key || ev.AbilityExecutionId is not Guid id ||
            ev.AbilityKey is not { } key || !owner.Abilities.TryGetValue(key,out var state) ||
            state.Definition.ClassKey != owner.Key) return;
        if (ev.Type == CombatEventType.Damage)
        {
            if (ev.IsPeriodic || ev.Amount is not > 0m ||
                !_rolls.Add((id,context.CurrentTimeSeconds)) || ev.ResultKey != "hit") return;
            Rolls++;
            // Rank 7 Bolt is learned at 38, giving half the level-60 chance.
            var chance = owner.Key switch { "shaman" => .073, "druid" => .079, _ => .08 };
            if (key is "lightning-bolt-rank7" or "lightning-overload-bolt-rank7") chance *= .5;
            if (context.Random.NextDouble() >= chance) return;
            Procs++;
            auras.ApplyAura(context,owner,new AuraDefinition {
                Key=Aura, Name="Revelation", DurationSeconds=15m
            },owner.Key,key,Aura);
            return;
        }

        // Buff masks 1323400 and 1323418 exclude Moonfire and Flame Shock.
        // Their direct hits can grant a charge without spending one.
        if (owner.Key == "druid" && key is not ("starfire" or "wrath" or "hurricane")) return;
        if (owner.Key == "shaman" && key is not ("lightning-bolt" or "lightning-bolt-rank7" or
            "chain-lightning" or "lightning-overload-bolt" or "lightning-overload-bolt-rank7" or
            "lightning-overload-chain" or "earth-shock" or "fire-nova" or "lava-burst")) return;
        var tick = ev.Type == CombatEventType.AbilityChannelTick;
        if ((!tick && ev.Type != CombatEventType.AbilityCastCompleted) ||
            context.GetAbilityExecution(id) is not { IsCancelled:false } execution ||
            (tick && !execution.IsChanneling) ||
            !owner.ActiveAuras.Any(a=>a.Definition.Key==Aura && a.IsActiveAt(context.CurrentTimeSeconds)) ||
            !state.Definition.Effects.Any(e=>e.EffectType==AbilityEffectTypes.DirectDamage &&
                e.CanCrit && e.ApplyOnChannelTick==tick)) return;
        if (tick) _chargedTicks.Add((id,context.CurrentTimeSeconds));
        else _chargedCasts.Add(id);
        Spent++;
        auras.RemoveAuras(context,owner,Aura,owner.Key,"Revelation spent on "+key);
    }
}
