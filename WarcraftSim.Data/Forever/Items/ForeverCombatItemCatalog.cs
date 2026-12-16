using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;

namespace WarcraftSim.Data.Forever.Items;

/// <summary>
/// Reusable Forever level-60 active item definitions. Items are regular abilities:
/// their resource/HP effects, damage, own cooldowns and shared cooldowns are
/// resolved by the standard combat engine. Inventory and usage strategy live in
/// CombatUseItemProcessor, not in the spell definitions.
/// </summary>
public static class ForeverCombatItemCatalog
{
    public const string ManaRuby = "mana-ruby";
    public const string ManaCitrine = "mana-citrine";
    public const string ManaJade = "mana-jade";
    public const string ManaAgate = "mana-agate";
    public const string MajorSpellblastingPotion = "major-spellblasting-potion";
    public const string SuperiorSpellblastingPotion = "superior-spellblasting-potion";
    public const string MajorManaPotion = "major-mana-potion";
    public const string SuperiorManaPotion = "superior-mana-potion";
    public const string SuperiorHealingPotion = "superior-healing-potion";
    public const string MinorHealthstone = "minor-healthstone";
    public const string LesserHealthstone = "lesser-healthstone";
    public const string Healthstone = "healthstone";
    public const string GreaterHealthstone = "greater-healthstone";
    public const string MajorHealthstone = "major-healthstone";
    public const string DarkRune = "dark-rune";
    public const string DemonicRune = "demonic-rune";
    public const string MightyRagePotion = "mighty-rage-potion";
    public const string MajorHealingPotion = "major-healing-potion";
    public const string ThoriumGrenade = "thorium-grenade";
    public const string IronGrenade = "iron-grenade";
    public const string CrystalCharge = "crystal-charge";
    public const string StratholmeHolyWater = "stratholme-holy-water";
    public const string DenseDynamite = "dense-dynamite";
    public const string GoblinSapperCharge = "goblin-sapper-charge";
    public const string MightyRageStrengthAura = "item-mighty-rage-strength";

    public static IReadOnlyList<AbilityDefinition> CreateAll() =>
    [
        CreateManaRuby(), CreateManaGem(ManaCitrine, "Mana Citrine", 775m, 925m),
        CreateManaGem(ManaJade, "Mana Jade", 550m, 650m),
        CreateManaGem(ManaAgate, "Mana Agate", 375m, 425m),
        Spellblasting(MajorSpellblastingPotion, "Major Spellblasting Potion"),
        Spellblasting(SuperiorSpellblastingPotion, "Superior Spellblasting Potion"),
        CreateMajorManaPotion(),CreateSuperiorManaPotion(),CreateSuperiorHealingPotion(),
        CreateHealthstone(MinorHealthstone, "Minor Healthstone", 120m),
        CreateHealthstone(LesserHealthstone, "Lesser Healthstone", 300m),
        CreateHealthstone(Healthstone, "Healthstone", 600m),
        CreateHealthstone(GreaterHealthstone, "Greater Healthstone", 960m),
        CreateHealthstone(MajorHealthstone, "Major Healthstone", 1440m),
        CreateRune(DarkRune, "Dark Rune"),
        CreateRune(DemonicRune, "Demonic Rune"), CreateMightyRagePotion(),
        CreateMajorHealingPotion(),
        Item(ThoriumGrenade, "Thorium Grenade", 60m, "engineering-explosive", 60m,
            AreaDamage("thorium-grenade-impact", 300m, 500m)),
        Item(IronGrenade, "Iron Grenade", 60m, "engineering-explosive", 60m,
            AreaDamage("iron-grenade-impact", 132m, 218m)),
        Item(CrystalCharge, "Crystal Charge", 60m, "engineering-explosive", 60m,
            AreaDamage("crystal-charge-impact", 383m, 517m)),
        Item(StratholmeHolyWater, "Stratholme Holy Water", 60m, "engineering-explosive", 60m,
            AreaDamage("stratholme-holy-water-impact", 438m, 562m, "holy")),
        CreateDenseDynamite(), CreateGoblinSapperCharge()
    ];

    private static AbilityDefinition Item(string key, string name, decimal cooldown,
        string group, decimal groupSeconds, params AbilityEffectDefinition[] effects) => new()
    {
        Key = key, Name = name, CooldownSeconds = cooldown,
        CastTimeSeconds = key is IronGrenade or ThoriumGrenade or DenseDynamite ? 1m : 0m,
        SharedCooldownGroupKey = group, SharedCooldownSeconds = groupSeconds,
        GlobalCooldownSeconds = 0m, IsOffGlobalCooldown = true,
        Effects = effects.ToList(), Tags = ["combat-use-item"]
    };

    // Forever spell data 1251932 and 1251931, category 4. The flat bonus
    // scales by each spell's coefficient, not once per damage event.
    public static decimal SpellblastingPower(string key) => key switch {
        MajorSpellblastingPotion => 47m,
        SuperiorSpellblastingPotion => 33m,
        _ => 0m
    };

    private static AbilityDefinition Spellblasting(string key, string name) =>
        Item(key, name, 120m, "combat-potion", 120m, new AbilityEffectDefinition {
            Key = key + "-buff", EffectType = AbilityEffectTypes.ApplyAura,
            TargetType = AbilityTargetTypes.Self, AuraKey = key,
            DurationSeconds = 30m, ResolutionType = CombatResolutionTypes.AlwaysHits,
            CanMiss = false, CanCrit = false
        });

    private static AbilityEffectDefinition Gain(string key, string resource,
        decimal minimum, decimal maximum) => new()
    {
        Key = key, EffectType = AbilityEffectTypes.ResourceChange,
        TargetType = AbilityTargetTypes.Self, ResourceKey = resource,
        ResourceChangeOperation = ResourceChangeOperationTypes.Gain,
        ResolutionType = CombatResolutionTypes.AlwaysHits, CanMiss = false, CanCrit = false,
        MinimumValue = minimum, MaximumValue = maximum
    };

    private static AbilityEffectDefinition HealthCost(string key, decimal minimum, decimal maximum) => new()
    {
        Key = key, EffectType = AbilityEffectTypes.HealthChange,
        TargetType = AbilityTargetTypes.Self,
        HealthChangeOperation = HealthChangeOperationTypes.Damage,
        ResolutionType = CombatResolutionTypes.AlwaysHits, CanMiss = false, CanCrit = false,
        MinimumValue = minimum, MaximumValue = maximum
    };

    private static AbilityEffectDefinition AreaDamage(string key, decimal minimum, decimal maximum, string school = "fire") => new()
    {
        Key = key, EffectType = AbilityEffectTypes.DirectDamage,
        TargetType = AbilityTargetTypes.Enemy, SchoolKey = school, MaxTargets = 9,
        ResolutionType = CombatResolutionTypes.AlwaysHits,
        MitigationType = DamageMitigationTypes.None,
        CanMiss = false, CanCrit = false,
        MinimumValue = minimum, MaximumValue = maximum
    };

    public static AbilityDefinition CreateManaRuby() => CreateManaGem(ManaRuby, "Mana Ruby", 1000m, 1200m);
    // Client-backed 1.60.1.70374+ conjure tooltips. Exact shared group policy
    // remains provisional pending a live Forever multi-gem cooldown observation.
    public static AbilityDefinition CreateManaGem(string key, string name, decimal min, decimal max)
    {
        if(key is not (ManaRuby or ManaCitrine or ManaJade or ManaAgate))
            throw new ArgumentException("Unknown conjured mana gem.", nameof(key));
        return Item(key,name,120m,"conjured-stone",120m,
            Gain(key+"-gain","mana",min,max));
    }

    // Client-facing Forever Major Mana Potion range; shared combat potion cooldown.
    public static AbilityDefinition CreateMajorManaPotion() => Item(
        MajorManaPotion,"Major Mana Potion",120m,"combat-potion",120m,
        Gain("major-mana-potion-gain","mana",1350m,2250m));

    // Forever item 13443: 900-1500 mana; item 3928: 700-900 health.
    // Published Forever item tooltips say 120s shared potion cooldown.
    // No additional speculative effects are granted.
    public static AbilityDefinition CreateSuperiorManaPotion() => Item(
        SuperiorManaPotion,"Superior Mana Potion",120m,"combat-potion",120m,
        Gain("superior-mana-potion-gain","mana",900m,1500m));
    public static AbilityDefinition CreateSuperiorHealingPotion() => Item(
        SuperiorHealingPotion,"Superior Healing Potion",120m,"combat-potion",120m,
        new AbilityEffectDefinition {
            Key="superior-healing-potion-heal",EffectType=AbilityEffectTypes.DirectHealing,
            TargetType=AbilityTargetTypes.Self,ResolutionType=CombatResolutionTypes.AlwaysHits,
            CanMiss=false,CanCrit=false,MinimumValue=700m,MaximumValue=900m
        });

    // Source: Forever client Create Healthstone ranks 1-5 (6201, 6202,
    // 5699, 11729, 11730), restoring 120/300/600/960/1440 life.
    // Client cooldown category 1153 is shared by Healthstones and mana gems.
    public static AbilityDefinition CreateHealthstone(string key,string name,decimal health)
    {
        if(key is not (MinorHealthstone or LesserHealthstone or Healthstone or
            GreaterHealthstone or MajorHealthstone))
            throw new ArgumentException("Unknown Healthstone type.",nameof(key));
        return Item(key,name,120m,"conjured-stone",120m,
            new AbilityEffectDefinition {
                Key=key+"-heal",EffectType=AbilityEffectTypes.DirectHealing,
                TargetType=AbilityTargetTypes.Self,ResolutionType=CombatResolutionTypes.AlwaysHits,
                CanMiss=false,CanCrit=false,MinimumValue=health,MaximumValue=health
            });
    }

    public static AbilityDefinition CreateRune(string key, string name)
    {
        if (key is not (DarkRune or DemonicRune))
            throw new ArgumentException("Unknown rune item.", nameof(key));
        // Health cost precedes the mana restore; a low-health caster should never
        // receive a free restore just because the health effect would be lethal.
        return Item(key, name, 120m, "mana-rune", 120m,
            HealthCost(key + "-health", 600m, 1000m),
            Gain(key + "-mana", "mana", 900m, 1500m));
    }

    /// <summary>Forever spell 17534, item 13446: heal 1050–1750;
    /// uses the shared 120s combat-potion group (provisional server policy).
    /// </summary>
    public static AbilityDefinition CreateMajorHealingPotion() => Item(
        MajorHealingPotion,"Major Healing Potion",120m,"combat-potion",120m,
        new AbilityEffectDefinition {
            Key="major-healing-potion-heal",EffectType=AbilityEffectTypes.DirectHealing,
            TargetType=AbilityTargetTypes.Self,ResolutionType=CombatResolutionTypes.AlwaysHits,
            CanMiss=false,CanCrit=false,MinimumValue=1050m,MaximumValue=1750m
        });

    public static AbilityDefinition CreateMightyRagePotion() => Item(MightyRagePotion,
        "Mighty Rage Potion", 120m, "combat-potion", 120m,
        Gain("mighty-rage", "rage", 45m, 75m),
        new AbilityEffectDefinition
        {
            Key = "mighty-rage-strength", EffectType = AbilityEffectTypes.ApplyAura,
            TargetType = AbilityTargetTypes.Self, AuraKey = MightyRageStrengthAura,
            DurationSeconds = 20m, ResolutionType = CombatResolutionTypes.AlwaysHits,
            CanMiss = false, CanCrit = false
        });

    public static AbilityDefinition CreateDenseDynamite() => Item(DenseDynamite,
        "Dense Dynamite", 60m, "engineering-explosive", 60m,
        AreaDamage("dense-dynamite-fire", 340m, 460m));

    public static AbilityDefinition CreateGoblinSapperCharge() => Item(GoblinSapperCharge,
        "Goblin Sapper Charge", 300m, "engineering-explosive", 60m,
        AreaDamage("sapper-fire", 450m, 750m),
        HealthCost("sapper-self-damage", 375m, 625m));
}
