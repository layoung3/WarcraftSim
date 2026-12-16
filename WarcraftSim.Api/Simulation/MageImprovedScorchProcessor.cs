using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

/// <summary>
/// Current Forever Improved Scorch (build 70532): Rank 1/2/3 has 33/67/100%
/// chance on a landed direct Scorch to apply +3% Fire vulnerability to damage
/// from this Mage only. Stacks cap at five, last thirty seconds and belong to
/// the actual target rather than an actor-wide boss fixture. A Scorch cannot
/// benefit from the stack it creates; damage rolls occur before this listener.
/// </summary>
public sealed class MageImprovedScorchProcessor : ICombatEventProcessor
{
    private readonly SimulationActorState _mage;
    private readonly AuraManager _auras;
    private readonly int _rank;
    private readonly Dictionary<string, AuraInstance> _targets =
        new(StringComparer.OrdinalIgnoreCase);

    public int Applications { get; private set; }
    public int Expirations { get; private set; }
    public int GetStacks(string targetKey, decimal now) =>
        _targets.TryGetValue(targetKey, out var s) && s.IsActiveAt(now) ? s.Stacks : 0;

    public MageImprovedScorchProcessor(SimulationActorState mage, AuraManager auras,int rank)
    {
        _mage=mage ?? throw new ArgumentNullException(nameof(mage));
        _auras=auras ?? throw new ArgumentNullException(nameof(auras));
        if(rank is <0 or >3)throw new ArgumentOutOfRangeException(nameof(rank));
        _rank=rank;
    }

    public decimal FireDamageMultiplier(string targetKey, decimal now) =>
        1m + GetStacks(targetKey,now)*.03m;

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if(_rank==0)return;
        if(ev.Type==CombatEventType.ActorDied && ev.TargetActorKey is { } deceased)
        {
            _targets.Remove(deceased);
            return;
        }
        if(ev.Type==CombatEventType.AuraRemoved && ev.EffectKey=="improved-scorch-stack" &&
           ev.TargetActorKey is { } removedKey)
        {
            // A queued removal can refer to an earlier application.
            if(_targets.TryGetValue(removedKey,out var current) &&
               current.InstanceId==ev.AuraInstanceId && _targets.Remove(removedKey)) Expirations++;
            return;
        }
        if (!MageProcEligibility.IsLandedDamage(ev, _mage) || ev.AbilityKey != "scorch" ||
            ev.TargetActorKey is not { } key || ev.IsPeriodic || ev.IsChannelTick)
            return;

        var enemy=context.GetActor(key);
        if(enemy is null || enemy.TeamKey==_mage.TeamKey)return;
        var chance=_rank switch {1=>33m,2=>67m,3=>100m,_=>0m};
        if((decimal)context.Random.NextDouble()*100m>=chance)return;

        // Both damage and manual stack predicates must read the same source-owned aura.
        // A hit exactly at expiry starts fresh even if removal is still queued.
        var active=GetStacks(key,context.CurrentTimeSeconds)>0;
        _targets[key]=_auras.ApplyAura(context,enemy,new AuraDefinition {
            Key="mage-improved-scorch-vulnerability",Name="Improved Scorch",
            DurationSeconds=30m,MaxStacks=5,
            StackingMode=active?AuraStackingMode.Stack:AuraStackingMode.Replace
        },_mage.Key,"improved-scorch","improved-scorch-stack");
        Applications++;
    }
}
