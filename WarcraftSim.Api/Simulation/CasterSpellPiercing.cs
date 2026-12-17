using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

// WoWSims Forever sim/core/spell_resistances.go (EV-0142). The caster
// training target has zero resistance. Curse cannot push it below zero.
internal sealed class CasterSpellPiercing(ICombatRollResolver rolls, IReadOnlyList<BossDamageWindow> windows) : ICombatRollResolver
{
    public CombatRollResult Resolve(SimulationContext context, SimulationActorState source,
        SimulationActorState target, AbilityDefinition ability, AbilityEffectDefinition effect) =>
        Resolve(context, source, target, ability, effect, CombatEffectDeliveryType.Direct);

    public CombatRollResult Resolve(SimulationContext context, SimulationActorState source,
        SimulationActorState target, AbilityDefinition ability, AbilityEffectDefinition effect,
        CombatEffectDeliveryType delivery)
    {
        var hit = rolls.Resolve(context, source, target, ability, effect, delivery);
        // EV-0142 excludes Hurricane, totems, binary Earth Shock and the ticks
        // of attached DoTs. Standalone Insect Swarm rolls on each tick.
        if (!hit.Landed) return hit;
        // Target modifiers apply at impact, including attached periodic ticks.
        if (target.Key == "target" && windows.Count != 0)
        {
            foreach (var window in windows)
            {
                var windowMultiplier = window.Multiplier(context.CurrentTimeSeconds, effect.SchoolKey);
                if (windowMultiplier == 1m) continue;
                if (windowMultiplier == 0m) return new CombatRollResult { ResultKey = "immune" };
                hit = Scale(hit, windowMultiplier);
                break;
            }
        }
        var eligible = delivery == CombatEffectDeliveryType.Periodic
            ? effect.Key == "insect-swarm-tick"
            : effect.Key is "wrath-impact" or "starfire-impact" or "moonfire-impact" or
                "lightning-bolt-impact" or "rank7-impact" or "chain-lightning-impact" or
                "overload-bolt-impact" or "overload-rank7-impact" or "overload-chain-impact" or
                "fire-nova-impact" or "flame-shock-impact";
        if (!eligible) return hit;

        var multiplier = RollMultiplier(context, source);
        return multiplier == 1m ? hit : Scale(hit, multiplier);
    }

    internal static decimal RollMultiplier(SimulationContext context, SimulationActorState source,
        decimal talentPiercing = 0m)
    {
        var piercing = source.Stats.Get("spell-penetration") + talentPiercing;
        if (piercing <= 0m) return 1m;
        var share = piercing / (piercing + 8m * source.Level + 19m);
        if (share < .01m) return 1m;
        var bonus = RollBonus(share, (decimal)context.Random.NextDouble());
        return 1m + bonus;
    }

    private static CombatRollResult Scale(CombatRollResult hit, decimal multiplier) =>
        new CombatRollResult
        {
            Landed = true, IsCritical = hit.IsCritical, ResultKey = hit.ResultKey,
            AmountMultiplier = hit.AmountMultiplier * multiplier
        };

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
