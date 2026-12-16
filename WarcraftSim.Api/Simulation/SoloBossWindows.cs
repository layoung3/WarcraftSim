using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

public sealed class SoloBossWindow
{
    public int Boss { get; set; }
    public string Name { get; set; } = "";
    public decimal Start { get; set; }
    public decimal End { get; set; }
    public decimal? CleaveFrom { get; set; }
    internal string Key => Boss == 1 ? "target" : $"boss-{Boss}";
}

// Each boss keeps a distinct identity across returns. Default actions stay
// on the earliest active window until that target becomes unavailable.
internal sealed class SoloBossWindows : ICombatEventProcessor
{
    public const string Change = "solo-boss-window";
    private readonly SoloBossWindow[] _windows = [];
    private readonly List<ForeverExternalTargetDebuffProcessor> _secondaryDebuffs = [];
    private readonly AbilityExecutor _executor;
    private readonly AuraManager _auras;
    private readonly string _owner;
    private readonly Dictionary<string,SimulationActorState> _bosses = [];

    public SoloBossWindows(SoloDpsEncounterScript? script, SimulationContext context, string owner,
        AbilityExecutor executor, AuraManager auras, ForeverExternalModifierSelection support)
    {
        _owner = owner;
        _executor = executor;
        _auras = auras;
        if (script?.Enabled != true || script.BossWindows is { Count: 0 }) return;
        if (script.BossWindows is not { Count: <= 40 } ||
            script.BossWindows.Any(w => w == null || w.Boss is < 1 or > 8 ||
                string.IsNullOrWhiteSpace(w.Name) || w.Name.Length > 60 || w.Start < 0 ||
                w.End > context.Options.DurationSeconds || w.Start >= w.End ||
                w.CleaveFrom < w.Start || w.CleaveFrom >= w.End) ||
            !script.BossWindows.Any(w => w.Boss == 1 && w.Start == 0))
            throw new ArgumentException("Check boss names and active windows. Boss 1 must start at pull.");
        _windows = script.BossWindows.OrderBy(w => w.Start).ToArray();
        var primary = context.GetActor("target")!;
        foreach (var group in _windows.GroupBy(w => w.Key))
        {
            if (group.Select(w => w.Name).Distinct().Count() > 1 ||
                group.Zip(group.Skip(1)).Any(pair => pair.First.End > pair.Second.Start))
                throw new ArgumentException("Each boss needs one name and non-overlapping windows.");
            var actor = primary;
            if (group.Key != primary.Key)
            {
                actor = new SimulationActorState { Key = group.Key, TeamKey = primary.TeamKey, Level = primary.Level };
                foreach (var (stat,value) in primary.Stats.Values) actor.Stats.Set(stat,value);
                actor.InitializeHealth(primary.MaximumHealth,0);
                context.AddActor(actor);
                if (support.TargetDebuffMode == "maintained")
                    _secondaryDebuffs.Add(new ForeverExternalTargetDebuffProcessor(support,60,auras,group.Key));
                context.SetScriptedTargetHealth(group.Key,script.Build(context.Options.DurationSeconds));
            }
            actor.Name = group.First().Name;
            _bosses.Add(group.Key,actor);
        }
    }

    public void Process(SimulationContext ctx, CombatEvent ev)
    {
        if (_windows.Length == 0) return;
        foreach (var debuffs in _secondaryDebuffs) debuffs.Process(ctx,ev);
        if (ev.Type == CombatEventType.SimulationStarted)
        {
            foreach (var time in _windows.SelectMany(w => new[] { w.Start, w.End, w.CleaveFrom ?? w.Start })
                .Distinct().Where(t => t > 0 && t < ctx.Options.DurationSeconds).Order())
                ctx.ScheduleEvent(new CombatEvent { Type = CombatEventType.ScriptedTargetStateChanged,
                    TimeSeconds = time, EffectKey = Change, SourceActorKey = _owner,
                    TargetActorKey = _windows.FirstOrDefault(w => w.Start <= time && time < w.End)?.Key,
                    Description = "Boss availability or cleave range changed" });
        }
        else if (ev.Type != CombatEventType.ScriptedTargetStateChanged || ev.EffectKey != Change) return;

        var now = ctx.CurrentTimeSeconds;
        var active = _windows.Where(w => w.Start <= now && now < w.End).ToArray();
        ctx.DefaultBossKey = active.FirstOrDefault()?.Key ?? "target";
        ctx.DefaultBossEnd = active.FirstOrDefault()?.End;
        var groups = ctx.CleaveGroups?.ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase)
            ?? new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key,actor) in _bosses)
        {
            var window = active.FirstOrDefault(w => w.Key == key);
            groups[key] = window == null || key == ctx.DefaultBossKey || window.CleaveFrom <= now ? 0 : -window.Boss;
            if (actor.IsAlive == (window != null)) continue;
            if (window == null)
            {
                foreach (var caster in ctx.Actors.Values)
                    if (caster.CurrentCastExecutionId is Guid id && ctx.GetAbilityExecution(id) is { } cast &&
                        cast.TargetActorKey == key && cast.AbilityKey != "evocation")
                        _executor.TryCancelCurrentCast(ctx,caster.Key);
                actor.InitializeHealth(actor.MaximumHealth,0);
                foreach (var aura in actor.ActiveAuras.Where(a => a.SourceActorKey != "configured-external").ToArray())
                    _auras.RemoveAura(ctx,actor,aura,"boss became inactive");
            }
            else actor.InitializeHealth(actor.MaximumHealth);
        }
        ctx.CleaveGroups = groups;
        if (now > 0)
            foreach (var caster in ctx.Actors.Values.Where(a => a.TeamKey != "enemy" && a.IsAlive))
                ctx.ScheduleEvent(new CombatEvent { Type = CombatEventType.RotationDecision, IsInternal = true,
                    TimeSeconds = now, SourceActorKey = caster.Key, TargetActorKey = ctx.DefaultBossKey });
    }
}
