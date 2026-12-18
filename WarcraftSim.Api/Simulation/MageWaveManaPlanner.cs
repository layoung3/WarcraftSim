using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

// A forecast changes rotation eligibility only. The ordinary executor owns
// cast locks, cooldowns, mana costs and the selected Evocation ticks.
internal sealed class MageWaveManaPlanner : ICombatEventProcessor
{
    private sealed record Wave(decimal Start, decimal End, decimal Cost, int Adds);
    private readonly List<Wave> _waves = [];
    private readonly MageInnervate _innervate;
    private readonly MageSimRequest _request;
    private readonly SimulationActorState _mage;
    private readonly RotationEntry _evocation;
    private readonly RotationProfile _rotation;
    private readonly int _originalPriority;
    private readonly List<RotationConditionDefinition> _threshold;
    private readonly decimal _channel;
    private readonly decimal _lead;
    private decimal? _started;
    private decimal? _plannedFor;
    private readonly Dictionary<decimal, decimal> _arrivalMana = [];

    public MageWaveManaPlanner(MageSimRequest request, RotationProfile rotation, SimulationActorState mage, MageWaveRotation waves, MageInnervate innervate)
    {
        _innervate = innervate;
        _request = request;
        _mage = mage;
        _rotation = rotation;
        _evocation = rotation.Entries.Single(e => e.AbilityKey == "evocation");
        _originalPriority = _evocation.Priority;
        _threshold = _evocation.Conditions;
        _channel = mage.Abilities["evocation"].Definition.ChannelDurationSeconds;
        // Leave room to finish the current hardcast and accept the next input.
        _lead = _channel + 3.5m + (request.InputLatencyMs ?? 0m) / 1000m;
        if (request.EvocationAtSeconds is decimal at &&
            (!request.UseEvocation || at < 0 || at >= request.DurationSeconds))
            throw new ArgumentException("Manual Evocation requires an enabled cast time within the fight.");
        if (!request.PlanWaveMana || request.SoloEncounter is not { Enabled: true, AddWindows: { } adds }) return;

        var normal = waves.NormalAreaSpells.Distinct().ToList();
        var grouped = adds.Any(a => a?.CleaveGroup != null || a?.PreferCleaveGroup == true);
        foreach (var group in adds.Where(a => a != null && a.MageAoe?.Mode != "skip")
            .GroupBy(a => (Start: a.SpawnTimeSeconds + (a.MageAoe?.DelaySeconds ?? 0m),
                           End: a.DespawnTimeSeconds - (a.MageAoe?.StopEarlySeconds ?? 0m)))
            .OrderBy(g => g.Key.Start))
        {
            var (start,end) = group.Key;
            // A permanent cleave target has no upcoming burst to pool for.
            // Leave normal threshold recovery available throughout that fight.
            if (start == 0m && end == request.DurationSeconds) continue;
            var focus = grouped ? waves.Focus(start) : group.First();
            if (focus == null || !group.Contains(focus)) continue;
            var plan = focus.MageAoe;
            var count = grouped ? group.Count(a => a.Pack == focus.Pack) : group.Count();
            var spells = plan?.Mode == "priority" ? plan.Priority : normal;
            if (spells.Count == 0 || end <= start || start < 0 || end > request.DurationSeconds) continue;
            if (plan?.FlamestrikeClearcastingOnly == true)
                spells = spells.Where(k => k != "flamestrike").ToList();
            var cost = Forecast(spells, end - start);
            if (cost > 0) _waves.Add(new Wave(start, end, cost, count));
        }
    }

    private decimal Forecast(List<string> spells, decimal duration)
    {
        // Simulate one area priority loop with base costs. Never assume future
        // Clearcasting, Judgement procs or item availability.
        var ready = new Dictionary<string, decimal>();
        decimal cost = 0, elapsed = 0;
        while (elapsed < duration)
        {
            var key = spells.FirstOrDefault(k => ready.GetValueOrDefault(k) <= elapsed &&
                (k != "flamestrike" || elapsed + 3m < duration) &&
                (k != "blizzard" || elapsed + 1m < duration));
            if (key == null) break;
            var spell = _mage.Abilities[key].Definition;
            cost += spell.ResourceCosts.FirstOrDefault(c => c.ResourceKey == "mana")?.Amount ?? 0m;
            var occupied = Math.Max(spell.GlobalCooldownSeconds, Math.Max(spell.CastTimeSeconds, spell.ChannelDurationSeconds));
            ready[key] = elapsed + (key == "flamestrike" ? spell.CastTimeSeconds + 8m : spell.CooldownSeconds);
            elapsed += Math.Max(1m, occupied) + (_request.InputLatencyMs ?? 0m) / 1000m;
        }
        return cost;
    }

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (_waves.Count == 0 && _request.EvocationAtSeconds == null) return;
        var now = context.CurrentTimeSeconds;
        if (ev.Type == CombatEventType.SimulationStarted)
        {
            var times = new HashSet<decimal>();
            if (_request.EvocationAtSeconds is decimal at) times.Add(at);
            foreach (var wave in _waves)
            {
                times.Add(wave.Start);
                if (wave.Start > _lead) times.Add(wave.Start - _lead);
            }
            foreach (var time in times.Where(t => t > 0))
                context.ScheduleEvent(new CombatEvent { Type = CombatEventType.RotationDecision,
                    TimeSeconds = time, SourceActorKey = "mage", TargetActorKey = "target", IsInternal = true });
            return;
        }
        if (ev.SourceActorKey != "mage") return;
        if (ev.Type == CombatEventType.AbilityChannelStarted && ev.AbilityKey == "evocation")
            _started ??= now;
        if (ev.Type != CombatEventType.RotationDecision) return;
        var pool = _mage.Resources["mana"];
        pool.AdvanceTo(now);
        if (_waves.Any(w => w.Start == now)) _arrivalMana.TryAdd(now, pool.Current);
        _evocation.Priority = _originalPriority;
        _evocation.Conditions = _threshold;
        var next = _waves.FirstOrDefault(w => w.Start > now);
        var active = _waves.Any(w => now >= w.Start && now < w.End);
        if (_request.EvocationAtSeconds is decimal manual)
        {
            ForceEvocation(_started == null && now >= manual);
        }
        else if (_request.UseEvocation && (active || next != null))
        {
            var ability = _mage.Abilities["evocation"];
            var ready = ability.GetNextReadyTime(now);
            // Prefer the most expensive pack weighted by targets. Reconsider
            // at each wave so a smaller pack can use an earlier cooldown.
            var best = _waves.Where(w => w.Start >= ready + _channel &&
                    w.Start < ready + ability.Definition.CooldownSeconds + _channel)
                .MaxBy(w => w.Cost * w.Adds);
            var due = !active && next != null && now >= next.Start - _lead && now + _channel <= next.Start;
            var shortfall = next != null && pool.Current < next.Cost - _innervate.Forecast(now, next.End);
            var needsRefill = pool.Current <= pool.Maximum * _request.EvocationBelowManaPercent / 100m ||
                pool.Maximum - pool.Current >= ability.Definition.Effects[0].MinimumValue * 2m;
            var use = due && ready <= now && needsRefill && (shortfall || best == next);
            if (use) _plannedFor = next!.Start;
            if (active || best != null || use || next != null && now + _channel > next.Start)
                ForceEvocation(use);
        }
        if (next == null || active || _request.CustomPriority.Count != 0 || _request.RotationPolicy != "adaptive") return;
        var reserve = Math.Min(pool.Maximum, next.Cost - _innervate.Forecast(next.Start, next.End));
        var margin = pool.Current + _innervate.Forecast(now, next.Start) - reserve;
        var fillerCost = _mage.Abilities["scorch"].Definition.ResourceCosts.FirstOrDefault()?.Amount ?? 0m;
        var canRefill = _request.UseEvocation && (_request.EvocationAtSeconds is decimal atSeconds
            ? _started == null && atSeconds + _channel <= next.Start
            : _mage.Abilities["evocation"].GetNextReadyTime(now) + _channel <= next.Start);
        // Prefer cheap fillers and free procs. Avoid starving the pack by
        // spending its last cast on a costly stacked Blast or instant nuke.
        foreach (var entry in _rotation.Entries)
        {
            if (!entry.IsEnabled || !_mage.Abilities.TryGetValue(entry.AbilityKey, out var state)) continue;
            var spell = state.Definition;
            var cost = spell.ResourceCosts.FirstOrDefault(c => c.ResourceKey == "mana")?.Amount ?? 0m;
            if (cost > 0 && cost > margin && (!canRefill || cost > fillerCost || next.Start - now < 6m))
                entry.IsEnabled = false;
        }
    }

    private void ForceEvocation(bool enabled)
    {
        _evocation.IsEnabled = enabled;
        if (!enabled) return;
        _evocation.Priority = -100;
        _evocation.Conditions = [];
    }

    public void WriteMetrics(SimulationRunResult run)
    {
        if (_request.EvocationAtSeconds is decimal requested)
            run.CustomMetrics["mage-evocation-requested"]=requested;
        if (_started is decimal actual) run.CustomMetrics["mage-evocation-start"]=actual;
        if (_plannedFor is decimal wave) run.CustomMetrics["mage-evocation-wave-start"]=wave;
        foreach (var (start,mana) in _arrivalMana)
            run.CustomMetrics["mage-wave-mana-at-"+start.ToString("G29",System.Globalization.CultureInfo.InvariantCulture)] = mana;
    }
}
