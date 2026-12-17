using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;

namespace WarcraftSim.Data.Forever.Hunter;

/// <summary>Baseline abilities available to all Forever Hunter specializations.</summary>
public static class ForeverHunterSharedAbilities
{
    // Level 60 PlayerExpectedStat, class 3. Maximum mana includes equipment and intellect.
    public const decimal Level60BaseMana = 1720m;
    // Rounded at spell creation, before Efficiency or Resourcefulness.
    internal static decimal ManaCost(decimal baseMana, decimal fraction) =>
        Math.Round(baseMana * fraction, MidpointRounding.AwayFromZero);
    internal static decimal ArcaneShotCost(decimal baseMana) => ManaCost(baseMana, .11m);
    internal static decimal MultiShotCost(decimal baseMana) => ManaCost(baseMana, .139m);

    // WoWSims Forever EV-0068 and EV-0069. Normalized specials use 2.8 s
    // for the RAP share, regardless of the equipped weapon's auto swing.
    internal static void ConfigureWeaponShot(AbilityDefinition shot, decimal min, decimal max,
        string powerKey, decimal rankBonus, decimal multiplier = 1m)
    {
        var effect = shot.Effects.Single();
        var bonus = rankBonus + (shot.Key is "aimed-shot" or "multi-shot" ? 9m : 0m);
        effect.MinimumValue = (min + bonus) * multiplier;
        effect.MaximumValue = (max + bonus) * multiplier;
        effect.ScalingStatKey = powerKey;
        effect.ScalingCoefficient = 2.8m / 14m * multiplier;
        if (shot.Key == "multi-shot")
        {
            shot.CastTimeSeconds = .5m;
            effect.MaxTargets = 3;
        }
        shot.CooldownOnCastCompletion = true;
        if (shot.Key is "aimed-shot" or "multi-shot")
        {
            shot.SharedCooldownGroupKey = "hunter-aimed-multi";
            shot.SharedCooldownSeconds = shot.CooldownSeconds;
        }
    }

    // Apply once to newly created owner spells. These ranks belong to the
    // allocation, regardless of which Hunter runner constructed the spell.
    // Spell masks and curves: WoWSims Forever 7f10bcf, spells_auto_gen.go.
    public static void ApplyShotTalents(AbilityDefinition spell, ForeverMarksmanshipHunterTalents talents)
    {
        // 19416 includes Volley (family flag 0x2000 in word 0) and
        // Summon Hawk (0x2000 in word 2), but excludes Rapid Fire.
        if (spell.Key is "aimed-shot" or "multi-shot" or "arcane-shot" or "serpent-sting" or
            "scatter-shot" or "sniper-shot" or "volley" or "summon-hawk")
            foreach (var cost in spell.ResourceCosts.Where(c => c.ResourceKey == "mana"))
                cost.Amount *= 1m - .03m * talents.Rank("efficiency");

        if (spell.Key == "rapid-fire")
            spell.CooldownSeconds = Math.Max(0m, spell.CooldownSeconds - 60m * talents.Rank("rapid-killing"));
        if (spell.Key == "arcane-shot")
        {
            spell.CooldownSeconds = Math.Max(0m, spell.CooldownSeconds - .30m * talents.Rank("improved-arcane-shot"));
            if (spell.SharedCooldownGroupKey == "hunter-arcane-hawk")
                spell.SharedCooldownSeconds = spell.CooldownSeconds;
        }
        if (spell.Key == "serpent-sting")
        {
            var tick = spell.Effects.Single(e => e.AuraKey == "serpent-sting");
            var factor = talents.Rank("improved-stings") switch {
                1 => 1.06m, 2 => 1.13m, 3 => 1.20m, _ => 1m
            };
            tick.MinimumValue *= factor;
            tick.MaximumValue *= factor;
            tick.ScalingCoefficient *= factor;
        }
    }

    /// <summary>Forever 70532 level-60 Rank 7, 120 Mana, +120 ranged AP until cancelled.</summary>
    public static AbilityDefinition CreateAspectOfTheHawk() => new()
    {
        Key = "aspect-of-the-hawk", Name = "Aspect of the Hawk", ClassKey = "hunter",
        RequiredLevel = 60, GlobalCooldownSeconds = 1.5m,
        ResourceCosts = [new AbilityResourceCost { ResourceKey = "mana", Amount = 120m }],
        ForbiddenSourceAuraKeys = ["hunter-aspect-hawk"],
        Effects = [new AbilityEffectDefinition {
            Key = "hawk-aspect-aura", EffectType = AbilityEffectTypes.ApplyAura,
            TargetType = AbilityTargetTypes.Self, AuraKey = "hunter-aspect-hawk",
            DurationSeconds = 3600m, ResolutionType = CombatResolutionTypes.AlwaysHits,
            CanMiss = false, CanCrit = false
        }]
    };

    /// <summary>Forever level-60 Rank 4: 110 Mana, +110 melee AP.</summary>
    public static AbilityDefinition CreateAspectOfTheBeast() => new()
    {
        Key = "aspect-of-the-beast", Name = "Aspect of the Beast", ClassKey = "hunter",
        RequiredLevel = 60, GlobalCooldownSeconds = 1.5m,
        ResourceCosts = [new AbilityResourceCost {ResourceKey="mana",Amount=110m}],
        ForbiddenSourceAuraKeys = ["hunter-aspect-beast"],
        Effects = [new AbilityEffectDefinition {
            Key = "beast-aspect-aura", EffectType=AbilityEffectTypes.ApplyAura,
            TargetType=AbilityTargetTypes.Self,AuraKey="hunter-aspect-beast",
            DurationSeconds=3600m,ResolutionType=CombatResolutionTypes.AlwaysHits,
            CanMiss=false,CanCrit=false
        }]
    };

    /// <summary>Forever 70532 Volley Rank 3: 490 Mana, six 112 Arcane pulses.</summary>
    public static AbilityDefinition CreateVolley(decimal damageMultiplier = 1m)
    {
        if (damageMultiplier < 0m) throw new ArgumentOutOfRangeException(nameof(damageMultiplier));
        return new AbilityDefinition {
            Key = "volley", Name = "Volley", ClassKey = "hunter", RequiredLevel = 58,
            GlobalCooldownSeconds = 1.5m,
            ResourceCosts = [new AbilityResourceCost { ResourceKey = "mana", Amount = 490m }],
            ChannelDurationSeconds = 6m, ChannelTickIntervalSeconds = 1m,
            Effects = [new AbilityEffectDefinition {
                Key = "volley-pulse", EffectType = AbilityEffectTypes.DirectDamage,
                TargetType = AbilityTargetTypes.Enemy, SchoolKey = "arcane",
                MitigationType = DamageMitigationTypes.None,
                ResolutionType = CombatResolutionTypes.Spell,
                CanMiss = true, CanCrit = true, MaxTargets = 9,
                ApplyOnChannelTick = true, MinimumValue = 112m,
                MaximumValue = 112m, DamageMultiplier = damageMultiplier
            }]
        };
    }

    /// <summary>Level 26 Rapid Fire: 100 Mana, 300-second cooldown, 40% melee and ranged haste for 15 seconds.</summary>
    public static AbilityDefinition CreateRapidFire(decimal cooldownSeconds = 300m, decimal durationSeconds = 15m)
    {
        var ability = new AbilityDefinition {
            Key = "rapid-fire", Name = "Rapid Fire", ClassKey = "hunter",
            ResourceCosts = [new AbilityResourceCost { ResourceKey = "mana", Amount = 100m }],
            CooldownSeconds = cooldownSeconds,
            IsOffGlobalCooldown = true,
            GlobalCooldownSeconds = 0m,
            Effects = [new AbilityEffectDefinition {
                Key = "rapid-fire-aura", EffectType = AbilityEffectTypes.ApplyAura,
                TargetType = AbilityTargetTypes.Self, AuraKey = "hunter-rapid-fire",
                DurationSeconds = durationSeconds,
                ResolutionType = CombatResolutionTypes.AlwaysHits,
                CanMiss = false, CanCrit = false
            }]
        };
        ability.ForbiddenSourceAuraKeys.Add("hunter-rapid-fire");
        return ability;
    }
}
