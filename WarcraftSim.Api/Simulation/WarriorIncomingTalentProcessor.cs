using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Combat;

namespace WarcraftSim.Api.Simulation;

/// <summary>Reaction talents using actual incoming boss damage events. The
/// current single-character DPS dummy does not attack, so these effects become
/// observable when the encounter/tank runner supplies incoming damage events.</summary>
public sealed class WarriorIncomingTalentProcessor : ICombatEventProcessor
{
    public const string EnrageBonusKey = "warrior-enrage-physical-bonus";
    private const string EnrageExpiration = "warrior-enrage-expire";
    private const string BloodCrazeTick = "warrior-blood-craze-tick";
    private readonly int _enrageRank, _bloodCrazeRank, _shieldSpecRank, _masterDefenseRank;
    private readonly bool _shieldEquipped;
    private decimal _enrageExpiresAt;
    private int _bloodCrazeGeneration;

    public WarriorIncomingTalentProcessor(WarriorSimRequest request)
    {
        _enrageRank = ForeverWarriorTalentCatalog.Rank(request, "enrage");
        _bloodCrazeRank = ForeverWarriorTalentCatalog.Rank(request, "blood-craze");
        _shieldSpecRank = ForeverWarriorTalentCatalog.Rank(request, "shield-specialization");
        _masterDefenseRank = ForeverWarriorTalentCatalog.Rank(request, "master-of-defense");
        _shieldEquipped = request.ShieldEquipped;
    }

    public void Process(SimulationContext context, CombatEvent ev)
    {
        var warrior = context.GetActor("warrior");
        if (warrior is null) return;
        if (ev.Type == CombatEventType.RotationDecision && ev.IsInternal)
        {
            if (ev.EffectKey == EnrageExpiration && context.CurrentTimeSeconds >= _enrageExpiresAt)
                SetEnrageBonus(warrior, 0m);
            if (ev.EffectKey == BloodCrazeTick &&
                ev.EncounterSequenceHitNumber == _bloodCrazeGeneration && warrior.IsAlive)
                Heal(context, warrior, warrior.MaximumHealth * _bloodCrazeRank / 600m, "blood-craze");
            return;
        }
        if (ev.Type != CombatEventType.Damage || ev.TargetActorKey != warrior.Key ||
            ev.SourceActorKey == warrior.Key) return;
        var amount = ev.Amount ?? 0m;
        if (_shieldEquipped && _masterDefenseRank > 0 &&
            (ev.ResultKey is "dodge" or "parry") &&
            context.Random.NextDouble() < 0.50d * _masterDefenseRank &&
            warrior.Resources.TryGetValue("rage", out var avoidedRage))
        {
            var gained = avoidedRage.Gain(5m);
            if (gained > 0m)
                context.EmitEvent(new CombatEvent
                {
                    TimeSeconds = context.CurrentTimeSeconds, Type = CombatEventType.ResourceChanged,
                    SourceActorKey = warrior.Key, TargetActorKey = warrior.Key,
                    AbilityKey = "master-of-defense", Amount = gained,
                    ResourceKey = "rage", ResourceTotalAfter = avoidedRage.Current
                });
        }
        if (_shieldEquipped && _shieldSpecRank > 0 &&
            (ev.ResultKey == "block" || (ev.BlockedAmount ?? 0m) > 0m) &&
            context.Random.NextDouble() < 0.2d * _shieldSpecRank &&
            warrior.Resources.TryGetValue("rage", out var rage))
        {
            var gained = rage.Gain(5m);
            if (gained > 0m)
                context.EmitEvent(new CombatEvent
                {
                    TimeSeconds = context.CurrentTimeSeconds, Type = CombatEventType.ResourceChanged,
                    SourceActorKey = warrior.Key, TargetActorKey = warrior.Key,
                    AbilityKey = "shield-specialization", Amount = gained,
                    ResourceKey = "rage", ResourceTotalAfter = rage.Current
                });
        }
        if (amount <= 0m) return;
        // EV-0304: crits taken guarantee a zero-bonus Enrage, which still
        // primes Gore Drinker. Use the newest proc's bonus on refresh
        // (provisional). Ordinary damaging hits keep their 30% roll.
        if (_enrageRank > 0 && (ev.IsCritical || context.Random.NextDouble() < 0.30d))
        {
            var bonus = ev.IsCritical ? 0m : 2m * _enrageRank;
            _enrageExpiresAt = context.CurrentTimeSeconds + 12m;
            SetEnrageBonus(warrior, bonus);
            // A real incoming-hit proc, separately observable from the
            // internal expiration driver; Gore Drinker can consume this trigger.
            context.EmitEvent(new CombatEvent
            {
                TimeSeconds=context.CurrentTimeSeconds,
                Type=CombatEventType.AbilityEffectImpact,
                SourceActorKey=warrior.Key,TargetActorKey=warrior.Key,
                AbilityKey="enrage",EffectKey="enrage-proc",
                Amount=bonus,
                Description="Enrage activated from incoming damage."
            });
            context.ScheduleEvent(new CombatEvent
            {
                TimeSeconds = _enrageExpiresAt, Type = CombatEventType.RotationDecision,
                SourceActorKey = warrior.Key, TargetActorKey = ev.SourceActorKey,
                EffectKey = EnrageExpiration, IsInternal = true
            });
        }
        if (_bloodCrazeRank > 0 && (ev.IsCritical || amount > warrior.MaximumHealth * 0.20m))
        {
            context.EmitEvent(new CombatEvent
            {
                TimeSeconds=context.CurrentTimeSeconds,
                Type=CombatEventType.AbilityEffectImpact,
                SourceActorKey=warrior.Key,TargetActorKey=warrior.Key,
                AbilityKey="blood-craze",EffectKey="blood-craze-proc",
                Amount=_bloodCrazeRank,
                Description="Blood Craze triggered by a critical or large incoming hit."
            });
            var generation = ++_bloodCrazeGeneration;
            for (var i = 1; i <= 6; i++)
                context.ScheduleEvent(new CombatEvent
                {
                    TimeSeconds = context.CurrentTimeSeconds + i,
                    Type = CombatEventType.RotationDecision,
                    SourceActorKey = warrior.Key, TargetActorKey = warrior.Key,
                    EffectKey = BloodCrazeTick, EncounterSequenceHitNumber = generation,
                    IsInternal = true
                });
        }
    }

    private static void SetEnrageBonus(SimulationActorState actor, decimal amount)
    {
        var old = actor.Stats.Get(EnrageBonusKey);
        actor.Stats.Set(EnrageBonusKey, amount);
        actor.Stats.Set("physical-damage-bonus-percent",
            actor.Stats.Get("physical-damage-bonus-percent") - old + amount);
    }

    private static void Heal(SimulationContext context, SimulationActorState warrior,
        decimal amount, string abilityKey)
    {
        var gained = warrior.Heal(amount);
        if (gained <= 0m) return;
        context.EmitEvent(new CombatEvent
        {
            TimeSeconds = context.CurrentTimeSeconds, Type = CombatEventType.Healing,
            SourceActorKey = warrior.Key, TargetActorKey = warrior.Key,
            AbilityKey = abilityKey, Amount = gained
        });
    }
}
