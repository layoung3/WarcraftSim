using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

// WoWSims Forever sim/core/spell_resistances.go (EV-0142). The Balance
// training target has zero resistance. Curse cannot push it below zero.
internal sealed class BalanceSpellPiercing(ICombatRollResolver rolls) : ICombatRollResolver
{
    public CombatRollResult Resolve(SimulationContext context, SimulationActorState source,
        SimulationActorState target, AbilityDefinition ability, AbilityEffectDefinition effect) =>
        Resolve(context, source, target, ability, effect, CombatEffectDeliveryType.Direct);

    public CombatRollResult Resolve(SimulationContext context, SimulationActorState source,
        SimulationActorState target, AbilityDefinition ability, AbilityEffectDefinition effect,
        CombatEffectDeliveryType delivery)
    {
        var hit = rolls.Resolve(context, source, target, ability, effect, delivery);
        // Hurricane is exempt. Moonfire's direct hit alone can pierce.
        // Insect Swarm rolls on each tick, never on the initial application.
        if (!hit.Landed || !(effect.Key is "wrath-impact" or "starfire-impact" or "moonfire-impact" ||
                effect.Key == "insect-swarm-tick" && delivery == CombatEffectDeliveryType.Periodic))
            return hit;

        var piercing = source.Stats.Get("spell-penetration");
        if (piercing <= 0m) return hit;
        var share = piercing / (piercing + 8m * source.Level + 19m);
        if (share < .01m) return hit;
        var bonus = RollBonus(share, (decimal)context.Random.NextDouble());
        return bonus == 0m ? hit : new CombatRollResult
        {
            Landed = true, IsCritical = hit.IsCritical, ResultKey = hit.ResultKey,
            AmountMultiplier = hit.AmountMultiplier * (1m + bonus)
        };
    }

    private static decimal RollBonus(decimal share, decimal roll)
    {
        if (share <= .1m)
            return roll < 1m - 7.5m * share ? 0m : roll < 1m - 2.5m * share ? .1m : .2m;
        // All outcomes from eight tenths upward are capped at 75%.
        for (int i = 0; i < 8; i++)
        {
            var step = i / 10m;
            roll -= Math.Max(0m, .5m - 2.5m * Math.Abs(step - share));
            if (roll < 0m) return step;
        }
        return .75m;
    }
}
