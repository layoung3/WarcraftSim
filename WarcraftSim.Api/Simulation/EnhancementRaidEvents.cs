using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

public sealed record EnhancementWeaponSwap(decimal AtSeconds, decimal SpeedSeconds,
    decimal Minimum, decimal Maximum, decimal AttackPowerDelta, decimal CritDeltaPercent);
public sealed record EnhancementMovement(decimal StartSeconds, decimal CastResumeSeconds,
    decimal MeleeResumeSeconds, bool GhostWolf = false);

/// <summary>Optional two-handed raid inputs. Equipment stats are deltas to the opening snapshot.</summary>
public sealed class EnhancementRaidEvents
{
    public EnhancementWeaponSwap? WeaponSwap { get; set; }
    public List<EnhancementMovement> Movement { get; set; } = [];
    public decimal? BlackhandsBreadthAtSeconds { get; set; }
    public bool TotemOfRage { get; set; }
    public bool HeartOfWyrmthalak { get; set; }
    public bool ShadowOil { get; set; }
    public decimal? StartingMana { get; set; }
    public bool DragonbreathChili { get; set; }

    internal void Validate(EnhancementShamanSimRequest r)
    {
        if (StartingMana < 0m || !r.UseRaidRotation || r.DualWield || r.MainHandImbue is not ("windfury" or "none")
            || r.ClassWideRotationPolicy == "custom" || r.UtilityScenario is not null || r.TargetDistanceYards > 5m
            || Movement is null || Movement.Count > 100 || BlackhandsBreadthAtSeconds < 0m
            || BlackhandsBreadthAtSeconds >= r.DurationSeconds)
            throw new ArgumentException("Raid events require a two-handed automatic melee raid profile.");
        if (WeaponSwap is {} w && (w.AtSeconds <= 0m || w.AtSeconds >= r.DurationSeconds
            || w.SpeedSeconds is < .5m or > 10m || w.Minimum < 0m || w.Maximum < w.Minimum
            || w.Maximum > 10000m || Math.Abs(w.CritDeltaPercent) > 100m || Math.Abs(w.AttackPowerDelta) > 10000m
            || w.AtSeconds < r.ManualCrowdPummelerAtSeconds + 30m))
            throw new ArgumentException("Invalid weapon swap or active Pummeler.");
        decimal last = -1m;
        foreach (var m in Movement)
        {
            if (m is null || m.StartSeconds <= last || m.StartSeconds < 0m || m.StartSeconds > m.CastResumeSeconds
                || m.CastResumeSeconds > m.MeleeResumeSeconds || m.MeleeResumeSeconds >= r.DurationSeconds
                || m.GhostWolf && r.Talents.Rank("improved-ghost-wolf") != 2
                || WeaponSwap is {} swap && swap.AtSeconds >= m.StartSeconds && swap.AtSeconds <= m.MeleeResumeSeconds)
                throw new ArgumentException("Invalid movement timing or unavailable instant Ghost Wolf.");
            last = m.MeleeResumeSeconds;
        }
    }
}

internal sealed class EnhancementRaidEventProcessor(EnhancementRaidEvents plan, SimulationActorState actor,
    AutoAttackDefinition weapon, AutoAttackProcessor autos, AbilityExecutor executor) : ICombatEventProcessor
{
    private decimal _nextChili, _nextOil;

    public void Schedule(SimulationContext context)
    {
        void At(decimal at, string key) => context.ScheduleEvent(new CombatEvent
        {
            Type = CombatEventType.EquipmentEffectActivation, TimeSeconds = at,
            SourceActorKey = actor.Key, EffectKey = key
        });
        if (plan.WeaponSwap is {} swap) At(swap.AtSeconds, "shaman-weapon-swap");
        foreach (var m in plan.Movement)
        {
            if (m.StartSeconds == 0m) Leave(context, m);
            else At(m.StartSeconds, "shaman-leave-melee");
            At(m.MeleeResumeSeconds, "shaman-resume-melee");
        }
    }

    private void Leave(SimulationContext ctx, EnhancementMovement m)
    {
        autos.Stop(ctx, actor.Key, weapon.Key);
        actor.Stats.Set("shaman-target-distance", 10m);
        actor.StartGlobalCooldown(m.StartSeconds, m.CastResumeSeconds - m.StartSeconds);
        if (m.GhostWolf && actor.Resources["mana"].Spend(100m))
            ctx.EmitEvent(new CombatEvent
            {
                Type = CombatEventType.ResourceChanged, SourceActorKey = actor.Key, TargetActorKey = actor.Key,
                TimeSeconds = ctx.CurrentTimeSeconds, AbilityKey = "ghost-wolf", ResourceKey = "mana",
                Amount = -100m, ResourceTotalAfter = actor.Resources["mana"].Current
            });
    }

    public void Process(SimulationContext ctx, CombatEvent ev)
    {
        if (ev.SourceActorKey != actor.Key || !actor.IsAlive) return;
        var time = ctx.CurrentTimeSeconds;
        if (ev.Type == CombatEventType.EquipmentEffectActivation)
        {
            switch (ev.EffectKey)
            {
                case "shaman-leave-melee":
                    Leave(ctx, plan.Movement.Single(x => x.StartSeconds == time));
                    break;
                case "shaman-resume-melee":
                    actor.Stats.Set("shaman-target-distance", 0m);
                    autos.Start(ctx, actor.Key, "target", weapon, 0m);
                    break;
                case "shaman-weapon-swap":
                    var swap = plan.WeaponSwap!;
                    autos.Stop(ctx, actor.Key, weapon.Key);
                    weapon.SwingIntervalSeconds = swap.SpeedSeconds;
                    weapon.DamageEffect.MinimumValue = swap.Minimum;
                    weapon.DamageEffect.MaximumValue = swap.Maximum;
                    weapon.DamageEffect.ScalingCoefficient = swap.SpeedSeconds / 14m;
                    if (actor.Abilities.TryGetValue("stormstrike", out var strike))
                    {
                        var hit = strike.Definition.Effects[0];
                        hit.MinimumValue = swap.Minimum;
                        hit.MaximumValue = swap.Maximum;
                    }
                    actor.Stats.Add("attack-power", swap.AttackPowerDelta);
                    actor.Stats.Add("shaman-main-hand-attack-power", swap.AttackPowerDelta);
                    actor.StartGlobalCooldown(time, 1.5m);
                    autos.Start(ctx, actor.Key, "target", weapon);
                    break;
            }
            return;
        }
        if (ev.Type != CombatEventType.Damage || ev.WeaponHandKey != "main-hand" || ev.Amount is not > 0m
            || ctx.GetActor(ev.TargetActorKey!) is not { IsAlive: true } target) return;
        // WoWSims Forever 7f10bcf, spells 27656/27655 and 15852/15851.
        void Proc(string key, decimal low, decimal high, decimal coefficient, string school = "fire")
        {
            executor.ExecuteBackgroundDirectDamage(ctx, actor, target, key, key, new AbilityEffectDefinition
            {
                Key = key + "-impact", EffectType = AbilityEffectTypes.DirectDamage, TargetType = AbilityTargetTypes.Enemy,
                SchoolKey = school, ResolutionType = CombatResolutionTypes.Spell, CanMiss = true, CanCrit = true,
                MinimumValue = low, MaximumValue = high, ScalingStatKey = "spell-power", ScalingCoefficient = coefficient
            });
        }
        if (plan.HeartOfWyrmthalak && (decimal)ctx.Random.NextDouble() < 1.95m * weapon.SwingIntervalSeconds / 60m)
            Proc("flame-lash", 112m, 168m, 0m);
        // Temporary enchant 25, spell 350026. Instant trigger with a separate 10s cooldown.
        if (plan.ShadowOil && time >= _nextOil && ctx.Random.NextDouble() < .15)
        {
            _nextOil = time + 10m;
            var bonus = .56m * actor.Stats.Get("shadow-damage");
            Proc("shadow-oil", 63m + bonus, 72m + bonus, .56m, "shadow");
        }
        if (plan.DragonbreathChili && time >= _nextChili && time < 600m && ctx.Random.NextDouble() < .05)
        {
            _nextChili = time + 10m;
            Proc("dragonbreath-chili", 57m, 73m, 1m);
        }
    }
}
