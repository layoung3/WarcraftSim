using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Data.Forever.Combat;

namespace WarcraftSim.Data.Forever.Shaman;

/// <summary>CP130 Forever Enhancement combat spells with explicit, adjustable
/// provisional max-level tuning. Weapon procs are handled by shared Core.</summary>
public static class ForeverEnhancementShamanSpellbook
{
    public static IReadOnlyList<AbilityDefinition> Create(ForeverEnhancementShamanTuning tuning,
        ForeverEnhancementShamanTalents talents, decimal spellPower, decimal weaponSpeed,
        decimal minimumWeaponDamage, decimal maximumWeaponDamage, bool dualWield = false, decimal baseMana = 1520m)
    {
        ArgumentNullException.ThrowIfNull(tuning);
        ArgumentNullException.ThrowIfNull(talents);
        if (baseMana < 0m || spellPower < 0m || weaponSpeed <= 0m || minimumWeaponDamage < 0m ||
            maximumWeaponDamage < minimumWeaponDamage || tuning.EarthShockDamage < 0m ||
            tuning.LightningBoltDamage < 0m)
            throw new ArgumentException("Invalid Enhancement spellbook values.");
        AbilityDefinition spell(string key, string name, decimal mana, decimal cast, decimal cd,
            AbilityEffectDefinition effect) => new()
        {
            Key = key, Name = name, ClassKey = "shaman", SpecializationKey = "enhancement",
            CastTimeSeconds = cast, GlobalCooldownSeconds = 1.5m, CooldownSeconds = cd,
            ResourceCosts = [new AbilityResourceCost { ResourceKey = "mana", Amount = Math.Max(0m, mana) }],
            Effects = [effect]
        };
        AbilityEffectDefinition nature(string key, decimal amount) => new()
        {
            Key = key, EffectType = AbilityEffectTypes.DirectDamage,
            TargetType = AbilityTargetTypes.Enemy,
            SchoolKey = "nature", ResolutionType = CombatResolutionTypes.Spell,
            MitigationType = DamageMitigationTypes.None, CanMiss = true, CanCrit = true,
            MinimumValue = amount, MaximumValue = amount
        };
        var focus = talents.Rank("shamanistic-focus") > 0 ? .55m : 1m;
        // Historical Shaman spell-specific passives, not a generic Nature modifier.
        // Preserve Enhancement tuning/coefficients and the existing Focus composition.
        // Rank zero keeps original decimal representation for legacy replay fingerprints.
        var convection = talents.Rank("convection") == 0 ? 1m : 1m - .02m * talents.Rank("convection");
        var concussion = talents.Rank("concussion") == 0 ? 1m : 1m + .01m * talents.Rank("concussion");
        var shock = spell("earth-shock", "Earth Shock", tuning.EarthShockMana * focus * convection,
            0m, talents.Rank("reverberation") == 0 ? 6m : 6m - .2m * talents.Rank("reverberation"),
            nature("earth-shock-hit", (tuning.EarthShockDamage + spellPower * (tuning.UseCurrentRanks ? .386m : .429m)) * concussion));
        var lightningDamage = (tuning.LightningBoltDamage + spellPower * .714m) * concussion;
        // Reactive Maelstrom captures this already-discounted base exactly once.
        var lightning = spell("lightning-bolt", "Lightning Bolt", tuning.LightningBoltMana * convection,
            2.5m, 0m, nature("lightning-bolt-hit", lightningDamage));
        var instant = spell("maelstrom-lightning-bolt", "Maelstrom Lightning Bolt", 0m,
            0m, 0m, nature("maelstrom-bolt-hit", lightningDamage));
        instant.RequiredSourceAuraKeys.Add("maelstrom-ready");
        var result = new List<AbilityDefinition> { shock, lightning };
        // The instant alias is only valid when five stacks remove the full cost/time.
        // Partial ranks use normal Lightning Bolt with the existing per-stack discounts.
        if (talents.Rank("maelstrom-weapon") == 5) result.Add(instant);
        if (talents.Rank("stormstrike") > 0)
        {
            var melee = new AbilityEffectDefinition
            {
                Key = "stormstrike-hit", EffectType = AbilityEffectTypes.DirectDamage,
                TargetType = AbilityTargetTypes.Enemy, SchoolKey = "physical",
                WeaponHandKey = WeaponHandKeys.MainHand,
                ResolutionType = ForeverCombatResolutionTypes.PlayerMeleeSpecial,
                AttackSkillStatKey = "main-hand-weapon-skill",
                MitigationType = DamageMitigationTypes.Armor,
                CanMiss = true, CanCrit = true, CanBeDodged = true, CanBeParried = true,
                MinimumValue = minimumWeaponDamage, MaximumValue = maximumWeaponDamage,
                ScalingStatKey = "attack-power",
                // Physical instant attacks use normalized AP contribution,
                // not live auto-attack weapon speed (Stage 2 contract).
                ScalingCoefficient = (dualWield
                    ? ForeverNormalizedWeaponSpeeds.OneHanded
                    : ForeverNormalizedWeaponSpeeds.TwoHanded) / 14m
            };
            result.Add(spell("stormstrike", "Stormstrike", Math.Round(baseMana * .08m, MidpointRounding.AwayFromZero), 0m, 8m, melee));
        }
        // Forever build 70532: Rage of the Farseer grants +30% melee
        // attack speed for 25 seconds, no cost, 3-minute cooldown.
        // A source-owned aura is applied by the ordinary executor. The
        // reactive processor adjusts and reschedules live weapon streams.
        if (talents.Rank("rage-of-the-farseer") > 0)
            result.Add(new AbilityDefinition
            {
                Key = "rage-of-the-farseer", Name = "Rage of the Farseer",
                ClassKey = "shaman", SpecializationKey = "enhancement",
                RequiredLevel = 40, CooldownSeconds = 180m,
                CastTimeSeconds = 0m, GlobalCooldownSeconds = 1.5m,
                Effects = [new AbilityEffectDefinition
                {
                    Key = "farseer-haste", EffectType = AbilityEffectTypes.ApplyAura,
                    TargetType = AbilityTargetTypes.Self,
                    AuraKey = "rage-of-the-farseer-haste", DurationSeconds = 25m,
                    ResolutionType = CombatResolutionTypes.AlwaysHits,
                    CanMiss = false, CanCrit = false
                }]
            });
        var shield = ForeverShamanSharedAbilities.CreateLightningShield();
        shield.ResourceCosts.Single(c => c.ResourceKey == "mana").Amount *= focus;
        result.Add(shield);
        result.Add(ForeverShamanSharedAbilities.CreateWindfuryTotem());
        result.Add(ForeverShamanTotemCalls.StrengthOfEarth());
        result.Add(ForeverShamanTotemCalls.Stoneskin());
        // Source-compatible Fire/Water totems: the same tested engine effects
        // are used by Elemental and Enhancement, not placeholder buffs.
        var support=ForeverElementalShamanSpellbook.Create(
            new ForeverElementalShamanTalents(),new ForeverElementalShamanTuning(),spellPower);
        foreach(var key in new[] {"searing-totem","mana-spring-totem"})
            result.Add(support.Single(a=>a.Key==key));
        result.AddRange(ForeverShamanWeaponImbues.CreateForHand("main-hand"));
        if (dualWield) result.AddRange(ForeverShamanWeaponImbues.CreateForHand("off-hand"));
        return result;
    }
}

public sealed class ForeverEnhancementShamanTuning
{
    public decimal? SpellCritPercent { get; set; }
    public bool UseCurrentRanks { get; set; }
    public static ForeverEnhancementShamanTuning Current() => new()
    {
        UseCurrentRanks = true, EarthShockDamage = 531m, LightningBoltDamage = 361.4m
    };
    public decimal EarthShockDamage { get; set; } = 410m;
    public decimal EarthShockMana { get; set; } = 450m;
    public decimal LightningBoltDamage { get; set; } = 540m;
    public decimal LightningBoltMana { get; set; } = 220m;
    public decimal WindfuryWeaponProcChancePercent { get; set; } = 20m;
    public decimal WindfuryWeaponBonusAttackPower { get; set; } = 333m;
    public decimal WindfuryWeaponInternalCooldownSeconds { get; set; } = 1.5m;
    public decimal MaelstromChancePerMeleePercentPerRank { get; set; } = 4m;
    public decimal ManaRegenPerSecond { get; set; } = 8m;
}
