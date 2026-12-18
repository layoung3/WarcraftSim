using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Core.Simulation.Healing;
using WarcraftSim.Data.Forever.Shaman;

namespace WarcraftSim.Api.Simulation;

internal sealed class ElementalRaidTotems(SimulationActorState owner, AuraManager auras,
    AbilityExecutor executor, FiveSecondManaRegenerationProcessor regen,
    ForeverElementalShamanTalents talents, decimal firePower, int searingRank) : ICombatEventProcessor
{
    private int _globes;
    private decimal _ready;
    private decimal _waterRegen;

    public void Process(SimulationContext context, CombatEvent ev)
    {
        var now = context.CurrentTimeSeconds;
        var mana = owner.Resources["mana"];
        if (ev.SourceActorKey == owner.Key && ev.Type == CombatEventType.AuraApplied)
        {
            if (ev.AbilityKey == "water-shield") _globes = 3;
            if (ev.AbilityKey == "searing-totem" && context.GetActor(ev.TargetActorKey!) is { } target)
            {
                var aura = target.ActiveAuras.First(a => a.Definition.Key == "searing-totem" && a.SourceActorKey == owner.Key);
                // EV-0011. A 2.2s attack, then 225ms between casts.
                for (var at = now + 2.2m; at < Math.Min(aura.ExpiresAtSeconds, context.Options.DurationSeconds); at += 2.425m)
                    context.ScheduleEvent(new CombatEvent { Type = CombatEventType.PeriodicTick, TimeSeconds = at,
                        IsInternal = true, SourceActorKey = owner.Key, TargetActorKey = target.Key,
                        EffectKey = "searing-attack", AbilityKey = "searing-totem", AuraInstanceId = aura.InstanceId });
            }
        }
        if (ev.Type == CombatEventType.PeriodicTick && ev.EffectKey == "searing-attack" &&
            context.GetActor(ev.TargetActorKey!) is { IsAlive: true } boss &&
            boss.ActiveAuras.Any(a => a.InstanceId == ev.AuraInstanceId && a.IsActiveAt(now)))
        {
            var damage = ((searingRank == 5 ? 39m : 47m) + .017m * firePower) * (1m + .05m * talents.Rank("call-of-flame"));
            executor.ExecuteBackgroundDirectDamage(context, owner, boss, "searing-totem", "Searing Totem",
                new AbilityEffectDefinition { Key = "searing-attack", EffectType = AbilityEffectTypes.DirectDamage,
                    TargetType = AbilityTargetTypes.Enemy, SchoolKey = "fire", ResolutionType = CombatResolutionTypes.Spell,
                    MitigationType = DamageMitigationTypes.None, CanMiss = true, CanCrit = true,
                    MinimumValue = damage, MaximumValue = damage });
        }

        bool Active(string key) => owner.ActiveAuras.Any(a => a.Definition.Key == key && a.IsActiveAt(now));
        if (ev.Type is CombatEventType.AuraApplied or CombatEventType.AuraRemoved &&
            ev.AbilityKey is "mana-spring-totem" or "mana-tide-totem")
        {
            // 1325257 supplies 363 every 3 seconds as flat regen for 13 seconds.
            mana.AdvanceTo(now);
            _waterRegen = Active("mana-tide-active") ? 121m : Active("mana-spring-totem") ? 5m : 0m;
            mana.RegenerationPerSecond = regen.NormalRate + _waterRegen;
        }
        // The five-second-rule processor recomputes the Spirit component on spend and expiry.
        if (_waterRegen > 0 && ev.SourceActorKey == owner.Key &&
            (ev.Type == CombatEventType.ResourceChanged && ev.ResourceKey == "mana" && ev.Amount < 0 ||
             ev.EffectKey == FiveSecondManaRegenerationProcessor.WakeKey))
            mana.RegenerationPerSecond = regen.NormalRate + _waterRegen;

        if (_globes == 0 || now < _ready || ev.Type != CombatEventType.Damage || ev.Amount is not > 0 ||
            !Active("water-shield")) return;
        if (ev.TargetActorKey != owner.Key && !(ev.SourceActorKey == owner.Key && ev.IsCritical && !ev.IsPeriodic &&
            ev.AbilityKey is "lightning-bolt" or "lightning-bolt-rank8" or "lightning-bolt-rank7" or
                "chain-lightning" or "flame-shock" or "earth-shock" or "fire-nova")) return;
        _ready = now + 3.5m;
        if (--_globes == 0) auras.RemoveAuras(context, owner, "water-shield", owner.Key, "Globes depleted");
        mana.AdvanceTo(now);
        var gain = mana.Gain(mana.Maximum * .02m);
        context.EmitEvent(new CombatEvent { TimeSeconds = now, Type = CombatEventType.ResourceChanged,
            SourceActorKey = owner.Key, TargetActorKey = owner.Key, AbilityKey = "water-shield",
            EffectKey = "water-shield-globe", ResourceKey = "mana", ResourceTotalAfter = mana.Current, Amount = gain });
    }
}
