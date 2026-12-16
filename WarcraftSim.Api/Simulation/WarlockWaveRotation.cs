using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

// Channel ticks use the original cast target as their cleave anchor.
// Explicit single-target maintenance (including Havoc) stays independent.
internal sealed class WarlockWaveRotation : ICombatEventProcessor
{
    private readonly SoloDpsAddWindow[] _adds = [];
    private readonly List<RotationEntry> _normal = [];
    private readonly Dictionary<string, RotationEntry> _overrides = [];
    private readonly bool _adaptive;
    private readonly RotationTargetDefinition _boss = new();
    private readonly RotationTargetDefinition _pack = new() { Mode = RotationTargetSelectionModes.Fixed };

    public WarlockWaveRotation(WarlockSimRequest request, RotationProfile rotation)
    {
        if (request.SoloEncounter is not { Enabled: true, AddWindows.Count: > 0 } script) return;
        _adaptive = request.RotationPolicy == "adaptive" && request.CustomPriority.Count == 0;
        _adds = script.AddWindows.Where(a => a != null).OrderByDescending(a => a.PreferCleaveGroup)
            .ThenBy(a => a.SpawnTimeSeconds).ToArray();
        _normal = rotation.Entries.Where(e => e.AbilityKey is ("rain-of-fire" or "hellfire") &&
            e.Target.Mode == RotationTargetSelectionModes.Default).ToList();
        foreach (var add in _adds)
            if (add.WarlockAoe is "rain-of-fire" or "hellfire")
                _overrides.TryAdd(add.WarlockAoe, new RotationEntry {
                    AbilityKey = add.WarlockAoe, Priority = -1, IsEnabled = false, Target = _pack
                });
        rotation.Entries.InsertRange(0, _overrides.Values);
    }

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (_adds.Length == 0 || ev.Type != CombatEventType.RotationDecision || ev.SourceActorKey != "warlock") return;
        var now = context.CurrentTimeSeconds;
        foreach (var entry in _overrides.Values) entry.IsEnabled = false;
        var active = _adds.FirstOrDefault(a => a.SpawnTimeSeconds <= now && now < a.DespawnTimeSeconds &&
            a.WarlockAoe != "skip");
        var skipped = active == null && _adds.Any(a => a.SpawnTimeSeconds <= now && now < a.DespawnTimeSeconds);
        _pack.ActorKey = active?.TargetKey;
        foreach (var entry in _normal)
        {
            entry.Target = active?.Pack > 0 ? _pack : _boss;
            if (!_adaptive) entry.IsEnabled = true;
            if (skipped || active?.WarlockAoe != null || _adaptive && active == null)
                entry.IsEnabled = false;
        }
        if (active?.WarlockAoe is string key && _overrides.TryGetValue(key, out var action))
        {
            var duration = context.GetActor("warlock")!.Abilities[key].Definition.ChannelDurationSeconds;
            action.IsEnabled = now + duration <= active.DespawnTimeSeconds;
        }
    }
}
