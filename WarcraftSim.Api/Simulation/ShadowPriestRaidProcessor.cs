using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Core.Simulation.Healing;

namespace WarcraftSim.Api.Simulation;

/// <summary>The raid opener starts at -1.5s. Its damage, mana debit and cooldown
/// occur at zero, with the GCD already elapsed. Other casts use ordinary timing.</summary>
internal sealed class ShadowPriestRaidTiming : IAbilityTimingProvider
{
    public AbilityTimingSnapshot Resolve(SimulationContext context, SimulationActorState source, AbilityDefinition ability) =>
        context.CurrentTimeSeconds == 0m && ability.Key == "mind-blast"
            ? new AbilityTimingSnapshot()
            : BaseAbilityTimingProvider.Instance.Resolve(context, source, ability);
}

internal sealed class ShadowPriestRaidProcessor(ShadowPriestSimRequest request, SimulationActorState priest,
    AbilityExecutor executor, AuraManager auras, FiveSecondManaRegenerationProcessor regen)
    : ICombatEventProcessor
{
    private int _flayTicks;

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (ev.Type == CombatEventType.SimulationStarted && request.UseMindBlast)
        {
            var opened = executor.TryStartAbility(context, priest.Key, "target", "mind-blast");
            if (!opened.Success) throw new ArgumentException($"Cannot precast Mind Blast. {opened.FailureReason}");
            priest.RegisterActionStarted(0m, .000001m, 0m);
        }
        if (ev.SourceActorKey != priest.Key || request.Talents.Rank("dark-inspiration") == 0) return;
        if (ev.AbilityKey == "dark-inspiration" && ev.Type is CombatEventType.AuraApplied or CombatEventType.AuraRemoved)
            regen.RefreshRate(context);
        if (ev.Type == CombatEventType.AbilityChannelStarted && ev.AbilityKey == "mind-flay") _flayTicks = 0;
        if (ev.Type != CombatEventType.Damage || ev.Amount is not > 0m) return;
        // Spell 1326168 triggers on a landed Blast or the last Flay tick.
        if (ev.AbilityKey == "mind-blast" || ev.AbilityKey == "mind-flay" && ++_flayTicks == 3)
            auras.ApplyAura(context, priest, new AuraDefinition
            {
                Key = "dark-inspiration", Name = "Dark Inspiration", DurationSeconds = 10m
            }, priest.Key, "dark-inspiration", "dark-inspiration");
    }

    public static decimal BonusRegen(ShadowPriestSimRequest request, SimulationActorState priest,
        SimulationContext context, decimal baseRegen)
    {
        if (!priest.ActiveAuras.Any(a => a.Definition.Key == "dark-inspiration" && a.IsActiveAt(context.CurrentTimeSeconds)))
            return 0m;
        var spirit = decimal.Floor(priest.Stats.Get("spirit") * (1m + .03m * request.Talents.Rank("dark-inspiration")));
        var boosted = request.StatAssumptions.SpiritManaRegenerationPerSecondPerPoint is { } rate
            ? spirit * rate
            : Math.Min(spirit, 50m) / 4m + Math.Max(spirit - 50m, 0m) / 8m;
        return boosted - baseRegen;
    }
}
