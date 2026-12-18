using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

/// <summary>WoWSims Forever pet decision grid (EV-0187). The ordinary ability
/// executor owns the GCD, costs, cooldowns, combat rolls and reporting.</summary>
internal sealed class HunterRaidPetAutocast(SimulationActorState pet, string target,
    AbilityExecutor executor, AutoAttackProcessor autos, string[] keys, bool manual)
    : ICombatEventProcessor
{
    private const decimal Step = .8m;
    private const decimal InheritanceInterval = 5.25m;
    private readonly decimal _baseFocusRate = pet.Resources["focus"].RegenerationPerSecond;
    private bool _rapid;
    private decimal _nextDecision = -1m;
    private readonly List<string> _ready = [];

    public void Process(SimulationContext context, CombatEvent ev)
    {
        var now = context.CurrentTimeSeconds;
        if (ev.Type == CombatEventType.SimulationStarted)
        {
            // Dash III is a separate pull action with its own Focus cost.
            executor.TryStartAbility(context, pet.Key, target, "pet-dash");
            Schedule(context, now + (decimal)context.Random.NextDouble() * InheritanceInterval,
                "pet-inherit-speed");
        }
        if (ev.Type is CombatEventType.AuraApplied or CombatEventType.AuraRemoved)
        {
            if (ev.TargetActorKey == "hunter" && ev.AbilityKey is "rapid-fire" or "deadly-aspects")
            {
                var hunter = context.GetActor("hunter")!;
                var focus = pet.Resources["focus"];
                focus.AdvanceTo(now);
                focus.RegenerationPerSecond = _baseFocusRate *
                    (Active(hunter, "hunter-rapid-fire", now) ? 1.4m : 1m) *
                    (Active(hunter, "deadly-aspects", now) ? 1.3m : 1m);
            }
            if (ev.TargetActorKey != pet.Key) return;
            if (ev.AbilityKey == "pet-frenzy") AdjustSwingSpeed(context);
            if (ev.AbilityKey == "pet-engaged")
            {
                _nextDecision = ev.Type == CombatEventType.AuraApplied ? now : -1m;
                if (_nextDecision >= 0m) Schedule(context, now, "pet-autocast");
            }
        }
        if (ev.Type != CombatEventType.RotationDecision || !ev.IsInternal || ev.SourceActorKey != pet.Key)
            return;
        if (ev.EffectKey == "pet-inherit-speed")
        {
            // Ranged haste speeds Focus. Only the owner's melee haste reaches
            // the pet's white swings, at the next pet inheritance update.
            _rapid = Active(context.GetActor("hunter")!, "hunter-rapid-fire", now);
            AdjustSwingSpeed(context);
            Schedule(context, now + InheritanceInterval, "pet-inherit-speed");
        }
        if (ev.EffectKey != "pet-autocast" || now != _nextDecision || !pet.IsAlive) return;
        pet.RefreshResources(now);
        _ready.Clear();
        foreach (var key in keys)
        {
            // The single-target autocaster skips area abilities (Savage Rend V).
            if (!manual && key == "pet-savage-rend" &&
                context.Actors.Values.Count(a => a.TeamKey == "enemy" && a.IsAlive) < 2) continue;
            var state = pet.Abilities[key];
            if (!state.IsReady(now) || state.Definition.ResourceCosts.Any(c =>
                !pet.Resources[c.ResourceKey].CanSpend(c.Amount))) continue;
            _ready.Add(key);
            if (manual) break;
        }
        var cast = pet.IsGlobalCooldownReady(now) && _ready.Count > 0 &&
            executor.TryStartAbility(context, pet.Key, target,
                _ready[manual ? 0 : context.Random.Next(_ready.Count)]).Success;
        _nextDecision = now + (cast ? Step * 2m : Step);
        Schedule(context, _nextDecision, "pet-autocast");
    }

    private static bool Active(SimulationActorState actor, string aura, decimal now) =>
        actor.ActiveAuras.Any(a => a.Definition.Key == aura && a.IsActiveAt(now));

    private void AdjustSwingSpeed(SimulationContext context)
    {
        var old = pet.Stats.Get("haste-percent");
        var frenzy = Active(pet, "pet-frenzy", context.CurrentTimeSeconds);
        var next = 100m * ((_rapid ? 1.4m : 1m) * (frenzy ? 1.3m : 1m) - 1m);
        if (old == next) return;
        pet.Stats.Set("haste-percent", next);
        autos.RescheduleForHasteChange(context, pet.Key, old, next);
    }

    private void Schedule(SimulationContext context, decimal at, string effect)
    {
        if (at >= context.Options.DurationSeconds) return;
        context.ScheduleEvent(new CombatEvent
        {
            Type = CombatEventType.RotationDecision, TimeSeconds = at,
            SourceActorKey = pet.Key, TargetActorKey = target,
            EffectKey = effect, IsInternal = true
        });
    }
}
