using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

/// <summary>
/// Provisional Forever 70707: Frostbite 5/10/15% after a landed Chill,
/// target-owned Frozen marker for five seconds. Stationary solo enemies
/// have no real movement/cast AI to interrupt. No low-rank proc farming.
/// Source: https://wowforevertalents.com/mage/talents/frostbite/
/// </summary>
public sealed class MageFrostbiteProcProcessor : ICombatEventProcessor
{
    private readonly SimulationActorState _mage;
    private readonly AuraManager _auras;
    private readonly decimal _chancePercent;
    private readonly bool _blizzardChills;
    private readonly HashSet<(Guid ExecutionId, decimal? TickTime, string Target)> _rolled = [];

    public int Procs { get; private set; }

    public MageFrostbiteProcProcessor(SimulationActorState mage, AuraManager auras,
        int ranks, int blizzardRanks)
    {
        if (ranks is < 0 or > 3)
            throw new ArgumentOutOfRangeException(nameof(ranks));
        _mage = mage;
        _auras = auras;
        _chancePercent = 5m * ranks;
        _blizzardChills = blizzardRanks > 0;
    }

    private bool AppliesChill(CombatEvent ev) => ev.IsChannelTick
        ? _blizzardChills && ev.AbilityKey == "blizzard"
        : !ev.IsPeriodic && ev.AbilityKey is "frostbolt" or "frost-blast" or "frostfire-bolt";

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (_chancePercent == 0m || !MageProcEligibility.IsLandedDamage(ev, _mage) ||
            ev.TargetActorKey is not { } key || !AppliesChill(ev))
            return;

        // Blizzard rolls separately for each tick on each target.
        if (ev.AbilityExecutionId is { } id &&
            !_rolled.Add((id, ev.IsChannelTick ? ev.TimeSeconds : null, key)))
            return;

        if (context.GetActor(key) is not { TeamKey: "enemy", IsAlive: true } victim)
            return;
        if ((decimal)context.Random.NextDouble() * 100m >= _chancePercent)
            return;

        _auras.ApplyAura(context, victim, new AuraDefinition
        {
            Key = "mage-frostbite-freeze",
            Name = "Frostbite (Frozen)",
            DurationSeconds = 5m
        }, _mage.Key, "frostbite", "frostbite-freeze");
        Procs++;
    }
}
