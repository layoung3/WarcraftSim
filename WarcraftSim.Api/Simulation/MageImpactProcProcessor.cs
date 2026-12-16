using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

/// <summary>
/// Provisional Forever 70707 talent Impact: 3/7/10% on landed direct Fire
/// spells; the 2-second stun is observable, but the stationary solo boss has
/// no enemy cast or movement AI to interrupt. Lower-level rank penalty unknown.
/// https://www.wowhead.com/forever/spell=11103/impact
/// </summary>
public sealed class MageImpactProcProcessor : ICombatEventProcessor
{
    private readonly SimulationActorState _mage;
    private readonly AuraManager _auras;
    private readonly decimal _chancePercent;
    private readonly HashSet<Guid> _rolledExecutions = [];

    public int Procs { get; private set; }

    public MageImpactProcProcessor(SimulationActorState mage, AuraManager auras, int ranks)
    {
        _mage = mage;
        _auras = auras;
        _chancePercent = ranks switch
        {
            0 => 0m,
            1 => 3m,
            2 => 7m,
            3 => 10m,
            _ => throw new ArgumentOutOfRangeException(nameof(ranks))
        };
    }

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (_chancePercent == 0m || !MageProcEligibility.IsLandedDamage(ev, _mage) ||
            ev.TargetActorKey is not { } victim || ev.SchoolKey != "fire" ||
            !MageProcEligibility.IsDirectFireSpell(ev))
            return;

        // Area spells get one roll per execution, shared across targets.
        if (ev.AbilityExecutionId is { } id && !_rolledExecutions.Add(id))
            return;

        var enemy = context.GetActor(victim);
        if (enemy is null || enemy.TeamKey == _mage.TeamKey || !enemy.IsAlive)
            return;
        if ((decimal)context.Random.NextDouble() * 100m >= _chancePercent)
            return;

        _auras.ApplyAura(context, enemy, new AuraDefinition
        {
            Key = "mage-impact-stun",
            Name = "Impact (stunned)",
            DurationSeconds = 2m
        }, _mage.Key, "impact", "impact-stun");
        Procs++;
    }
}
