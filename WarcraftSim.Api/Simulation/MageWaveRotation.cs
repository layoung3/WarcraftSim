using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

public sealed class MageWavePlan
{
    public string Mode { get; set; } = "auto";
    public List<string> Priority { get; set; } = [];
    public bool FlamestrikeClearcastingOnly { get; set; }
    public decimal FlamestrikeCoveragePercent { get; set; } = 100m;
    public bool ExcludeBoss { get; set; }
    public decimal DelaySeconds { get; set; }
    public decimal StopEarlySeconds { get; set; }
}

// Keep the normal rotation intact. On each decision a wave can override its
// area spells while leaving single-target fallback and resource checks available.
internal sealed class MageWaveRotation : ICombatEventProcessor
{
    private static bool Area(string key) => key is "arcane-explosion" or "flamestrike" or
        "blast-wave" or "frost-nova" or "blizzard" or "cone-of-cold";
    private readonly List<SoloDpsAddWindow> _adds = [];
    private readonly Dictionary<string, RotationEntry> _overrides = [];
    private readonly List<RotationEntry> _normal = [];
    private readonly List<RotationEntry> _automaticTargets = [];
    private readonly RotationTargetDefinition _addTarget = new() { Mode = RotationTargetSelectionModes.Fixed };
    private readonly RotationTargetDefinition _defaultTarget = new();

    public IEnumerable<string> NormalAreaSpells => _normal.Select(entry => entry.AbilityKey);

    private static bool Alive(SoloDpsAddWindow add, decimal now) =>
        now >= add.SpawnTimeSeconds && now < add.DespawnTimeSeconds;

    private static bool Available(SoloDpsAddWindow add, decimal now) =>
        Alive(add, now) && (add.MageAoe is not { } plan ||
            plan.Mode != "skip" && now >= add.SpawnTimeSeconds + plan.DelaySeconds &&
            now < add.DespawnTimeSeconds - plan.StopEarlySeconds);

    public MageWaveRotation(MageSimRequest request, RotationProfile rotation,
        SimulationActorState mage, SimulationContext context)
    {
        _normal = rotation.Entries.Where(e => Area(e.AbilityKey)).ToList();
        if (request.SoloEncounter is not { Enabled: true, AddWindows: { } windows } ||
            !windows.Any(a => a?.MageAoe != null || a?.CleaveGroup != null || a?.PreferCleaveGroup == true)) return;
        _adds = windows.OrderByDescending(a => a?.PreferCleaveGroup).ThenBy(a => a?.SpawnTimeSeconds).ToList();
        var byKey = new Dictionary<string, SoloDpsAddWindow>(StringComparer.OrdinalIgnoreCase);
        var boundaries = new HashSet<decimal>();
        foreach (var add in _adds)
        {
            if (add == null || string.IsNullOrWhiteSpace(add.TargetKey) || !byKey.TryAdd(add.TargetKey, add))
                throw new ArgumentException("Wave targets must be unique configured enemies.");
            if (add.MageAoe is not { } p) continue;
            if (p.FlamestrikeCoveragePercent is < 0m or > 100m)
                throw new ArgumentException("Flamestrike ground coverage must be between 0 and 100 percent.");
            if (p.Mode is not ("auto" or "skip" or "priority") ||
                p.DelaySeconds < 0 || p.StopEarlySeconds < 0 ||
                p.Mode != "skip" && p.DelaySeconds + p.StopEarlySeconds >= add.DespawnTimeSeconds - add.SpawnTimeSeconds)
                throw new ArgumentException("Choose a valid AoE mode and leave time to cast during the wave.");
            if (p.Mode == "skip") continue;
            if (p.DelaySeconds > 0) boundaries.Add(add.SpawnTimeSeconds + p.DelaySeconds);
            if (p.StopEarlySeconds > 0) boundaries.Add(add.DespawnTimeSeconds - p.StopEarlySeconds);
            if (p.Mode != "priority") continue;
            if (p.Priority is not { Count: > 0 and <= 6 } || p.Priority.Distinct().Count() != p.Priority.Count)
                throw new ArgumentException("Select a nonempty list of distinct area spells.");
            foreach (var key in p.Priority)
            {
                if (!Area(key) || !mage.Abilities.ContainsKey(key) ||
                    key == "blast-wave" && request.Talents.Rank(key) == 0)
                    throw new ArgumentException($"Unsupported or unlearned Mage wave spell: {key}");
                _overrides.TryAdd(key, new RotationEntry { AbilityKey = key, IsEnabled = false });
            }
        }
        _automaticTargets = _normal.Where(e => e.Target.Mode == RotationTargetSelectionModes.Default).ToList();
        rotation.Entries.InsertRange(0, _overrides.Values);
        var effects = new HashSet<AbilityEffectDefinition>();
        foreach (var spell in mage.Abilities.Values.Where(a => Area(a.Definition.Key)))
            foreach (var effect in spell.Definition.Effects)
            {
                effects.Add(effect);
                if (spell.Definition.Key == "arcane-explosion")
                    effect.MaxTargets = Math.Max(effect.MaxTargets, request.AdditionalTargets + 1);
            }
        context.AreaTargetFilter = (effect, target) =>
        {
            if (!effects.Contains(effect)) return true;
            var now = context.CurrentTimeSeconds;
            if (target.Key == "target")
                return context.CleaveGroups != null || !_adds.Any(a => Alive(a, now) && a.MageAoe?.ExcludeBoss == true);
            return !byKey.TryGetValue(target.Key, out var add) || Available(add, now);
        };
        foreach (var at in boundaries)
            context.ScheduleEvent(new CombatEvent { Type = CombatEventType.RotationDecision,
                TimeSeconds = at, SourceActorKey = "mage", TargetActorKey = "target", IsInternal = true });
    }

    internal SoloDpsAddWindow? Focus(decimal now) => _adds.FirstOrDefault(a => Available(a, now));

    // The first Blizzard tick is one second in. Flamestrike must land
    // before the target leaves. Instant spells can use the last open GCD.
    private static bool CanLand(string key, SoloDpsAddWindow add, decimal now)
    {
        var lead = key switch { "flamestrike" => 3m, "blizzard" => 1m, _ => 0m };
        return now + lead < add.DespawnTimeSeconds - (add.MageAoe?.StopEarlySeconds ?? 0m);
    }

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (_adds.Count == 0 || ev.Type != CombatEventType.RotationDecision || ev.SourceActorKey != "mage") return;
        // The specialization processor refreshes the normal entries before each decision.
        foreach (var entry in _overrides.Values) entry.IsEnabled = false;
        var now = context.CurrentTimeSeconds;
        // Ground-effect conditions must check the add's aura when the boss
        // is out of range. Preserve explicitly targeted custom actions.
        var active = Focus(now);
        var clearcasting = context.GetActor("mage")!.ActiveAuras.Any(a =>
            a.Definition.Key == "mage-clearcasting" && a.IsActiveAt(now));
        if (active?.MageAoe?.FlamestrikeClearcastingOnly == true && !clearcasting)
            foreach (var entry in _normal.Where(e => e.AbilityKey == "flamestrike")) entry.IsEnabled = false;
        var anchor = context.CleaveGroups != null
            ? (active?.Pack > 0 ? active : null)
            : _adds.FirstOrDefault(a => Available(a, now) && a.MageAoe?.ExcludeBoss == true);
        _addTarget.ActorKey = anchor?.TargetKey;
        foreach (var entry in _automaticTargets)
        {
            entry.Target = anchor == null ? _defaultTarget : _addTarget;
            if (anchor != null && !CanLand(entry.AbilityKey, anchor, now)) entry.IsEnabled = false;
        }
        var wave = _adds.FirstOrDefault(a => Available(a, now) && a.MageAoe?.Mode == "priority" &&
            (context.CleaveGroups == null || a.Pack == active?.Pack));
        if (wave == null && (active != null || !_adds.Any(a => Alive(a, now)))) return;
        foreach (var entry in _normal) entry.IsEnabled = false;
        if (wave?.MageAoe is not { } plan) return;
        for (int i = 0; i < plan.Priority.Count; i++)
        {
            var entry = _overrides[plan.Priority[i]];
            entry.Priority = i - plan.Priority.Count;
            entry.IsEnabled = CanLand(entry.AbilityKey, wave, now) &&
                (entry.AbilityKey != "flamestrike" || !plan.FlamestrikeClearcastingOnly || clearcasting);
            entry.Target.Mode = RotationTargetSelectionModes.Fixed;
            entry.Target.ActorKey = wave.TargetKey;
        }
    }
}
