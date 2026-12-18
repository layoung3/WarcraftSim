using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Rogue;

namespace WarcraftSim.Api.Simulation;

/// <summary>
/// Weapon-local poison configuration and charges. Physical hits, not incoming attacks,
/// trigger applications. Deadly ticks are independent of weapon swings and maintain
/// per-target stacks and refreshable expiration. Raid Instant Poison VI uses
/// the WoWSims Forever spell table and its measured attack power share.
/// </summary>
public sealed class RoguePoisonProcessor : ICombatEventProcessor
{
    public static readonly IReadOnlySet<string> Supported = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "none", "instant", "deadly", "wound", "crippling", "mind-numbing" };

    private sealed class DeadlyState
    {
        public int Stacks;
        public decimal Expires;
        public decimal NextTick;
    }
    private readonly RogueSimRequest _request;
    private readonly SimulationActorState _rogue;
    private readonly AuraManager _auras;
    private readonly AbilityExecutor _executor;
    private readonly Dictionary<string, DeadlyState> _deadly = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _remaining = new(StringComparer.OrdinalIgnoreCase);
    public int Applications { get; private set; }
    public int DeadlyTicks { get; private set; }
    public int ChargesRemaining(string hand) => _remaining.GetValueOrDefault(hand);
    public int DeadlyStacks(string target) => _deadly.TryGetValue(target, out var s) ? s.Stacks : 0;

    public RoguePoisonProcessor(RogueSimRequest request, SimulationActorState rogue,
        AuraManager auras, AbilityExecutor executor)
    {
        _request = request; _rogue = rogue; _auras = auras; _executor = executor;
        _remaining[WeaponHandKeys.MainHand] = request.PoisonChargesPerWeapon;
        _remaining[WeaponHandKeys.OffHand] = request.PoisonChargesPerWeapon;
    }
    public void Process(SimulationContext ctx, CombatEvent ev)
    {
        if (ev.SourceActorKey != _rogue.Key) return;
        if(_request.UseClassWideTalents && ev.Type==CombatEventType.AuraRemoved && ev.AbilityKey=="deadly-poison" &&
            ev.TargetActorKey is {} removed && _deadly.TryGetValue(removed,out var removedState) &&
            ctx.CurrentTimeSeconds<removedState.Expires)removedState.Stacks=0;
        if (ev.Type == CombatEventType.RotationDecision && ev.EffectKey == "rogue-deadly-tick" &&
            ev.TargetActorKey is { } tickTarget)
        {
            Tick(ctx, tickTarget);
            return;
        }
        if (ev.TargetActorKey is null || ev.IsPeriodic) return;
        // The landed melee application rolls a main-hand proc even when
        // the first damage comes later. Death Mark (1325758) suppresses weapon procs
        // via ATTR_EX_4_SUPPRESS_WEAPON_PROCS. Ticks and self buffs never roll.
        var hand = ev.Type switch
        {
            CombatEventType.AuraApplied when _request.UseRaidRotation &&
                ev.AbilityKey is "garrote" or "rupture" or "expose-armor"
                => WeaponHandKeys.MainHand,
            CombatEventType.Damage when ev.Amount > 0m &&
                ev.AbilityKey is not ("instant-poison" or "deadly-poison" or "blade-flurry-cleave")
                => ev.WeaponHandKey,
            _ => null
        };
        if (hand is not (WeaponHandKeys.MainHand or WeaponHandKeys.OffHand)) return;
        var poison = hand == WeaponHandKeys.MainHand ? _request.MainHandPoison : _request.OffHandPoison;
        if (poison == "none" || _remaining[hand] == 0) return;
        var venomActive = _rogue.ActiveAuras.Any(a => a.Definition.Key == "venom" &&
            a.IsActiveAt(ctx.CurrentTimeSeconds));
        // Deadly IV (11354) rolls at 30%, then checks spell hit on application.
        var baseChance = _request.UseRaidRotation && poison == "deadly" ? 30m : _request.Tuning.InstantPoisonChancePercent;
        var chance = Math.Clamp(baseChance +
            _request.Talents.Rank("improved-poisons") * 2m +
            (venomActive ? (_request.UseClassWideTalents ? 20m : 10m) : 0m), 0m, 100m);
        if ((decimal)ctx.Random.NextDouble() * 100m >= chance) return;
        var target = ctx.GetActor(ev.TargetActorKey);
        if (target is not { IsAlive: true }) return;
        var preservation = Math.Clamp(_request.Talents.Rank("improved-poisons") *
            _request.Tuning.PoisonChargePreservationChancePerRank, 0m, 100m);
        if ((decimal)ctx.Random.NextDouble() * 100m >= preservation)
            --_remaining[hand];
        Applications++;
        switch (poison)
        {
            case "instant":
                var damage = _request.UseRaidRotation ? 106m : _request.Tuning.PoisonDamage;
                _executor.ExecuteBackgroundDirectDamage(ctx, _rogue, target,
                    "instant-poison", "Instant Poison", new AbilityEffectDefinition {
                        Key = "poison-hit", EffectType = AbilityEffectTypes.DirectDamage,
                        TargetType = AbilityTargetTypes.Enemy, SchoolKey = "nature",
                        ResolutionType = CombatResolutionTypes.Spell, CanMiss = true, CanCrit = true,
                        MinimumValue = damage, MaximumValue = damage,
                        ScalingStatKey=_request.UseClassWideTalents ? "attack-power" : null,
                        ScalingCoefficient = _request.UseRaidRotation ? .01205m : _request.UseClassWideTalents ? .01m : 0m
                    });
                break;
            case "deadly":
                if (!_request.UseRaidRotation || SpellLands(ctx, _rogue)) ApplyDeadly(ctx, target);
                break;
            default:
                // Utility poisons do not invent DPS on a stationary training target.
                _auras.ApplyAura(ctx, target, new AuraDefinition {
                    Key = $"{poison}-poison", Name = $"{poison} poison", DurationSeconds =
                        _request.Tuning.UtilityPoisonDurationSeconds,
                    HealingReceivedMultiplier = poison == "wound"
                        ? 1m - _request.Tuning.WoundPoisonHealingReductionPercent / 100m
                        : 1m,
                    CastTimeMultiplier = poison == "mind-numbing"
                        ? _request.Tuning.MindNumbingPoisonCastTimeMultiplier
                        : 1m
                }, _rogue.Key, $"{poison}-poison", $"{poison}-debuff");
                break;
        }
    }

    private static bool SpellLands(SimulationContext context, SimulationActorState source) =>
        (decimal)context.Random.NextDouble() * 100m <
        83m + source.Stats.Get("spell-hit-chance-percent") + source.Stats.Get("spell-hit-percent");

    // Spell 11337, WoWSims sim/rogue/poisons.go (EV-0086, EV-0267).
    // Level 60 vs 63, no innate Nature resistance. Malice affects spell
    // crit too, but melee avoidance, Precision and Cold Blood do not apply.
    internal static CombatRollResult RollInstant(SimulationContext context, SimulationActorState source,
        RogueSimRequest request, decimal bonus)
    {
        if (!SpellLands(context, source))
            return CombatRollResult.Miss();
        var crit = (decimal)context.Random.NextDouble() * 100m <
            source.Stats.Get("spell-critical-chance-percent") + request.Talents.Rank("malice");
        // One damage roll covers both the 106 base and the live AP contribution.
        var roll = 1m + ((decimal)context.Random.NextDouble() - .5m) * .2769230902194977m;
        return new CombatRollResult
        {
            Landed = true, IsCritical = crit,
            ResultKey = crit ? CombatResultTypes.Critical : CombatResultTypes.Hit,
            AmountMultiplier = bonus * roll * (crit ? 1.5m : 1m)
        };
    }

    /// <summary>One real enemy dispel attempt against this Rogue's live coating.
    /// The rank roll protects the aura; successful removal also cancels Deadly ticks.</summary>
    public bool TryDispel(SimulationContext context,SimulationActorState target,string poison)
    {
        if(!Supported.Contains(poison) || poison is "none" or "instant")return false;
        var key=$"{poison}-poison";
        if(!target.ActiveAuras.Any(a=>a.Definition.Key==key && a.SourceActorKey==_rogue.Key && a.IsActiveAt(context.CurrentTimeSeconds)))return false;
        if(_request.UseClassWideTalents && _request.Talents.Rank("vile-poisons")>0 &&
            (decimal)context.Random.NextDouble()*100m<8m*_request.Talents.Rank("vile-poisons"))return false;
        _auras.RemoveAuras(context,target,key,_rogue.Key,"enemy poison dispel");
        if(poison=="deadly" && _deadly.TryGetValue(target.Key,out var state))state.Stacks=0;
        return true;
    }
    private void ApplyDeadly(SimulationContext ctx, SimulationActorState target)
    {
        if (!_deadly.TryGetValue(target.Key, out var s))
            _deadly[target.Key] = s = new DeadlyState();
        var wasActive = s.Stacks > 0 && s.Expires > ctx.CurrentTimeSeconds;
        s.Stacks = wasActive ? Math.Min(5, s.Stacks + 1) : 1;
        s.Expires = ctx.CurrentTimeSeconds + _request.Tuning.DeadlyPoisonDurationSeconds;
        _auras.ApplyAura(ctx, target, new AuraDefinition {
            Key = "deadly-poison", Name = "Deadly Poison", DurationSeconds =
                _request.Tuning.DeadlyPoisonDurationSeconds, StackingMode = AuraStackingMode.Stack, MaxStacks = 5
        }, _rogue.Key, "deadly-poison", "deadly-stack");
        if (!wasActive)
        {
            s.NextTick = ctx.CurrentTimeSeconds + _request.Tuning.DeadlyPoisonTickIntervalSeconds;
            Schedule(ctx, target.Key, s.NextTick);
        }
    }
    private void Tick(SimulationContext ctx, string targetKey)
    {
        if (!_deadly.TryGetValue(targetKey, out var s) || s.Stacks == 0 ||
            ctx.CurrentTimeSeconds > s.Expires || ctx.CurrentTimeSeconds != s.NextTick) return;
        var target = ctx.GetActor(targetKey);
        if (target is not { IsAlive: true }) return;
        // Route periodic poison damage through Stage 3's shared damage/absorb
        // pipeline. The aura was already applied by a landed proc: ticks must
        // not reroll application misses, but can receive current poison bonuses.
        // EV-0086, build 71309 raised the per-stack tick from 18 to 24,
        // scaling its AP share by the same factor.
        var amount = (_request.UseRaidRotation ? 24m : _request.Tuning.DeadlyPoisonDamagePerStack) * s.Stacks;
        var share = _request.UseRaidRotation ? .0089m * 24m / 18m : .009m;
        _executor.ExecuteBackgroundDirectDamage(ctx, _rogue, target,
            "deadly-poison", "Deadly Poison",
            new AbilityEffectDefinition {
                Key = "deadly-tick", EffectType = AbilityEffectTypes.DirectDamage,
                TargetType = AbilityTargetTypes.Enemy, SchoolKey = "nature",
                ResolutionType = CombatResolutionTypes.Spell,
                CanMiss = false, CanCrit = false,
                MinimumValue = amount, MaximumValue = amount,
                ScalingStatKey=_request.UseClassWideTalents ? "attack-power" : null,
                ScalingCoefficient=_request.UseClassWideTalents ? share*s.Stacks : 0m
            }, deliveryType: CombatEffectDeliveryType.Periodic);
        DeadlyTicks++;
        s.NextTick += _request.Tuning.DeadlyPoisonTickIntervalSeconds;
        if (s.NextTick <= s.Expires) Schedule(ctx, targetKey, s.NextTick);
        else s.Stacks = 0;
    }
    private void Schedule(SimulationContext ctx, string target, decimal time)
    {
        if (time > ctx.Options.DurationSeconds) return;
        ctx.ScheduleEvent(new CombatEvent {
            TimeSeconds = time, Type = CombatEventType.RotationDecision,
            SourceActorKey = _rogue.Key, TargetActorKey = target,
            EffectKey = "rogue-deadly-tick", IsInternal = true
        });
    }
}
