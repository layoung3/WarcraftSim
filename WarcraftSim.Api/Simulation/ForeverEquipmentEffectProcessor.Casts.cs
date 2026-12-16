using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

public sealed partial class ForeverEquipmentEffectProcessor
{
    private readonly bool _snowy;
    private Instance? _delivery;
    private int _hitsRemaining;
    private decimal _deliveryExpires;

    private void MarkDelivery(SimulationContext context, Instance bot)
    {
        _delivery = bot;
        _hitsRemaining = bot.Rng.Next(6, 9) / (_snowy ? 2 : 1);
        _deliveryExpires = context.CurrentTimeSeconds + bot.Effect.DurationSeconds;
    }

    private void UpdateCastBonuses(SimulationContext context, CombatEvent ev, bool cast)
    {
        if (_active.Count == 0 && _delivery is null) return;
        if (context.GetActor(_actorKey) is not { } actor || ev.AbilityKey is null ||
            !actor.Abilities.ContainsKey(ev.AbilityKey) || ev.AbilityKey == "mage-ignite") return;
        if (!cast && (ev.IsPeriodic || ev.ResolutionType != "spell")) return;

        // Completed casts spend Unstable Power after the triggering spell resolves.
        // Ascendance builds on landed spell hits. Neither change extends its timer.
        foreach (var item in _effects)
        {
            if (!_active.TryGetValue(item.Id, out var buff)) continue;
            if (cast && item.Effect.ItemId == 19950)
            {
                var remaining = buff.StatBonuses["spell-power"] - 17m;
                if (remaining <= 0m) EndCastBonus(context, actor, item);
                else
                {
                    buff.StatBonuses["spell-power"] = remaining;
                    actor.Stats.Add("spell-power", -17m);
                }
            }
            if (!cast && item.Effect.ItemId == 22678)
            {
                if (buff.Stacks == 5) EndCastBonus(context, actor, item);
                else
                {
                    ApplyDelta(context, actor, buff.StatBonuses);
                    _active[item.Id] = buff with { Stacks = buff.Stacks + 1 };
                }
            }
        }

        if (cast || _delivery is not { } bot || ev.TargetActorKey != _targetKey) return;
        if (context.CurrentTimeSeconds >= _deliveryExpires)
        {
            _delivery = null;
            return;
        }
        if (--_hitsRemaining > 0) return;
        _delivery = null;
        if (context.GetActor(_targetKey) is not { IsAlive: true } target) return;
        _executor.ExecuteBackgroundDirectDamage(context, actor, target,
            "equipment-" + bot.Id, bot.Effect.Key, new AbilityEffectDefinition {
                Key = "equipment-" + bot.Id + "-damage",
                EffectType = AbilityEffectTypes.DirectDamage,
                TargetType = AbilityTargetTypes.Enemy,
                ResolutionType = CombatResolutionTypes.Spell, SchoolKey = "fire",
                CanMiss = true, CanCrit = true, MinimumValue = 467m, MaximumValue = 467m
            });
    }

    private void EndCastBonus(SimulationContext context, SimulationActorState actor, Instance item) =>
        _auras.RemoveAuras(context, actor, "equipment-" + item.Id, _actorKey, "Final spell consumed the bonus.");
}
