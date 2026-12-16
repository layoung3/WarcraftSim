using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

/// <summary>
/// Explicit external support auras. "initial-only" expires naturally.
/// "maintained" replaces the aura at expiry without granting damage, a cast,
/// or a stacking second stat source. All stat adjustments are balanced by
/// the ORIGINAL aura InstanceId, including a boundary at encounter end.
/// </summary>
public sealed class ForeverExternalTargetDebuffProcessor : ICombatEventProcessor
{
    private readonly AuraManager _auras;
    private readonly string _targetKey;
    private readonly IReadOnlyList<ForeverExternalModifierDefinition> _effects;
    private readonly bool _maintained;
    private readonly bool _wisdom;
    private readonly Dictionary<Guid,ForeverExternalModifierDefinition> _active=[];
    public int Applications { get; private set; }

    public ForeverExternalTargetDebuffProcessor(
        ForeverExternalModifierSelection selection,int level,
        AuraManager auras,string targetKey="target")
    {
        _auras=auras??throw new ArgumentNullException(nameof(auras));
        _targetKey=targetKey;
        // Enforce valid policy and all the catalog's source/stacking/level gates.
        _effects=ForeverExternalModifierCatalog.Resolve(selection,level)
            .Where(x=>x.Category=="target-debuff").ToArray();
        _wisdom=_effects.Any(x=>x.Key=="judgement-of-wisdom");
        _maintained=selection.TargetDebuffMode=="maintained";
    }

    private void Apply(SimulationContext context,SimulationActorState target,
        ForeverExternalModifierDefinition effect)
    {
        var aura=_auras.ApplyAura(context,target,new AuraDefinition {
            Key="cp173-"+effect.Key,Name=effect.Name,
            DurationSeconds=effect.DurationSeconds,
            StackingMode=AuraStackingMode.Replace
        },"configured-external",effect.Key,"cp173-external");
        foreach(var (stat,value) in effect.Stats)
            target.Stats.Add(stat,value);
        _active.Add(aura.InstanceId,effect);
        Applications++;
    }

    // Spell 20355 rolls 50% per eligible landed spell hit. Each Arcane
    // Missile is a separate triggered direct spell (10274 or 25346).
    private void TryWisdom(SimulationContext context,CombatEvent ev)
    {
        if(ev.SourceActorKey!="mage" || ev.TargetActorKey!=_targetKey ||
           ev.ResultKey is not ("hit" or "critical") || ev.IsPeriodic ||
           ev.IsChannelTick && ev.AbilityKey!="arcane-missiles" || ev.AbilityKey is null)
            return;
        var mage=context.GetActor("mage");
        var target=context.GetActor(_targetKey);
        if(mage is null || target is null || !mage.IsAlive ||
           !mage.Abilities.TryGetValue(ev.AbilityKey,out var spell) || spell.Definition.ClassKey!="mage" ||
           !mage.Resources.TryGetValue("mana",out var mana) ||
           !target.ActiveAuras.Any(a=>a.Definition.Key=="cp173-judgement-of-wisdom" &&
               a.SourceActorKey=="configured-external" && a.IsActiveAt(context.CurrentTimeSeconds)) ||
           context.Random.NextDouble()>=.5) return;
        mana.AdvanceTo(context.CurrentTimeSeconds);
        var restored=mana.Gain(target.Stats.Get("judgement-of-wisdom-mana"));
        if(restored<=0m)return;
        context.EmitEvent(new CombatEvent {
            TimeSeconds=context.CurrentTimeSeconds,Type=CombatEventType.ResourceChanged,
            SourceActorKey=mage.Key,TargetActorKey=mage.Key,AbilityKey="judgement-of-wisdom",
            EffectKey="judgement-of-wisdom-mana",ResourceKey="mana",Amount=restored,
            ResourceTotalAfter=mana.Current,Description=$"Judgement of Wisdom restored {restored:0.##} mana."
        });
    }

    public void Process(SimulationContext context,CombatEvent ev)
    {
        if(_wisdom && ev.Type==CombatEventType.Damage)TryWisdom(context,ev);
        if(ev.Type==CombatEventType.SimulationStarted)
        {
            if(_wisdom && context.GetActor("mage") is null)
                throw new ArgumentException("External Judgement of Wisdom currently supports Mage spell hits only.");
            var target=context.GetActor(_targetKey) ??
                throw new InvalidOperationException($"External debuff target '{_targetKey}' missing.");
            foreach(var selectedEffect in _effects)
                Apply(context,target,selectedEffect);
        }
        if (_maintained && ev.Type == CombatEventType.ScriptedTargetStateChanged &&
            ev.EffectKey == SoloBossWindows.Change && context.GetActor(_targetKey) is { IsAlive: true } active)
            foreach (var effectToRestore in _effects)
                if (!_active.Values.Contains(effectToRestore)) Apply(context,active,effectToRestore);
        if(ev.Type==CombatEventType.AuraRemoved &&
           string.Equals(ev.TargetActorKey,_targetKey,StringComparison.OrdinalIgnoreCase) &&
           ev.AuraInstanceId is Guid id && _active.Remove(id,out var effect))
        {
            var target=context.GetActor(_targetKey);
            if(target is null)return;
            foreach(var (stat,value) in effect.Stats)
                target.Stats.Add(stat,-value);

            // Reapply only once a real aura instance has expired; no extra
            // effects, additional stacks, spell damage or resource benefits.
            // Do not reapply at/after the simulation's final timestamp.
            if(_maintained && target.IsAlive &&
               context.CurrentTimeSeconds+0.000001m<context.Options.DurationSeconds)
                Apply(context,target,effect);
        }
    }
}
