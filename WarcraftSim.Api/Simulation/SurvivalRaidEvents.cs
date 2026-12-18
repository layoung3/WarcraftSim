using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

public sealed record SurvivalMeleeWindow(decimal StartSeconds, decimal EndSeconds,
    decimal? TrapTargetDistanceYards = null);
public sealed record SurvivalManaReturn(decimal AtSeconds, decimal Amount, bool Blessing = false);

/// <summary>Optional constraints for a raid reconstruction. Melee intervals
/// describe time in reach, with travel on either side. Damage still rolls.</summary>
public sealed class SurvivalRaidEvents
{
    // Null rolls the talent normally. An explicit timeline is for
    // conditioning a replay on observed aura applications and refreshes.
    public List<decimal>? ObservedExposePreySeconds { get; set; }
    public bool UseMeasuredTrapTiming { get; set; }
    public bool HeartOfWyrmthalak { get; set; }
    public bool BlackrockSlicer { get; set; }
    public List<SurvivalMeleeWindow> MeleeWindows { get; set; } = [];
    public List<SurvivalManaReturn> WisdomReturns { get; set; } = [];

    internal void Validate(SurvivalHunterSimRequest request)
    {
        if (!request.UseRaidRotation || MeleeWindows is null || MeleeWindows.Count > 200 ||
            WisdomReturns is null || WisdomReturns.Count > 2000 ||
            WisdomReturns.Any(r => r is null || r.AtSeconds < 0 || r.AtSeconds >= request.DurationSeconds ||
                r.Amount is <= 0m or > 1000m) ||
            (BlackrockSlicer && (!request.TwoHandedMeleeWeapon || request.UseOffhandWeapon)) ||
            (MeleeWindows.Count > 0 && (request.CombatMode != "weave" || !request.WeaveStartRanged)))
            throw new ArgumentException("Invalid Survival raid inputs or melee opening stance.");

        if (ObservedExposePreySeconds is { } observed &&
            (request.Talents.Rank("expose-prey") == 0 || !request.ApplyHuntersMark ||
             observed.Count > 2000 || observed.Any(t => t < 0m || t >= request.DurationSeconds)))
            throw new ArgumentException("Observed Expose Prey requires the talent, Mark and in-fight times.");

        var earliest = request.WeaveTravelSeconds;
        foreach (var window in MeleeWindows)
        {
            if (window is null || window.TrapTargetDistanceYards is < 0m or > 100m ||
                window.StartSeconds < earliest || window.StartSeconds >= window.EndSeconds ||
                window.EndSeconds > request.DurationSeconds)
                throw new ArgumentException("Melee windows require sorted intervals with travel time between visits.");
            earliest = window.EndSeconds + 2m * request.WeaveTravelSeconds;
        }
    }
}

// WoWSims Forever 7f10bcf, stat_bonus_procs_auto_gen.go, items 22321 and 13285.
// Roll per landed weapon attack at base speed. Exclude proc damage and DoTs.
internal sealed class SurvivalWeaponProcs(SurvivalRaidEvents plan,
    SurvivalHunterSimRequest request, SimulationActorState hunter, AbilityExecutor executor) : ICombatEventProcessor
{
    private readonly Dictionary<string, int> _wounds = [];

    public void Process(SimulationContext ctx, CombatEvent ev)
    {
        if (ev.SourceActorKey != hunter.Key || ev.TargetActorKey is null ||
            ctx.GetActor(ev.TargetActorKey) is not { IsAlive: true } target) return;
        if (ev.Type == CombatEventType.RotationDecision && ev.IsInternal && ev.EffectKey == "slicer-tick")
        {
            if (_wounds.GetValueOrDefault(target.Key) == ev.EncounterSequenceHitNumber)
                Hit(ctx, target, "wound", 13m, 13m, periodic: true);
            return;
        }
        if (ev.Type != CombatEventType.Damage || ev.IsPeriodic || ev.Amount is not > 0m) return;
        var melee = HunterOffTreeMeleeActions.IsMeleeAttack(ev.AbilityKey);
        if (!melee && ev.AbilityKey is not ("auto-shot" or "aimed-shot" or "multi-shot" or
            "arcane-shot" or "scatter-shot" or "sniper-shot")) return;
        var t = request.Tuning;
        var speed = !melee ? t.RangedWeaponSpeedSeconds :
            ev.AbilityKey == "offhand-auto" ? t.OffhandWeaponSpeedSeconds : t.MeleeWeaponSpeedSeconds;
        bool Proc() => (decimal)ctx.Random.NextDouble() < 1.95m * speed / 60m;
        if (plan.HeartOfWyrmthalak && Proc())
            Hit(ctx, target, "flame-lash", 112m, 168m);
        if (!plan.BlackrockSlicer || !melee || !Proc() || !Hit(ctx, target, "wound", 50m, 150m))
            return;
        var generation = _wounds[target.Key] = _wounds.GetValueOrDefault(target.Key) + 1;
        for (int tick = 1; tick <= 10 && ctx.CurrentTimeSeconds + tick < request.DurationSeconds; tick++)
            ctx.ScheduleEvent(new CombatEvent {
                Type = CombatEventType.RotationDecision, IsInternal = true, EffectKey = "slicer-tick",
                SourceActorKey = hunter.Key, TargetActorKey = target.Key,
                TimeSeconds = ctx.CurrentTimeSeconds + tick, EncounterSequenceHitNumber = generation
            });
    }

    private bool Hit(SimulationContext ctx, SimulationActorState target, string key,
        decimal min, decimal max, bool periodic = false)
    {
        var physical = key == "wound";
        return executor.ExecuteBackgroundDirectDamage(ctx, hunter, target, key, key, new AbilityEffectDefinition
        {
            Key = periodic ? "wound-tick" : key + "-impact",
            EffectType = AbilityEffectTypes.DirectDamage, TargetType = AbilityTargetTypes.Enemy,
            SchoolKey = physical ? "physical" : "fire",
            ResolutionType = physical ? CombatResolutionTypes.Melee : CombatResolutionTypes.Spell,
            MitigationType = physical ? DamageMitigationTypes.Armor : DamageMitigationTypes.None,
            CanMiss = !periodic, CanCrit = true, MinimumValue = min, MaximumValue = max
        }, deliveryType: periodic ? CombatEffectDeliveryType.Periodic : CombatEffectDeliveryType.Direct).Landed;
    }
}
