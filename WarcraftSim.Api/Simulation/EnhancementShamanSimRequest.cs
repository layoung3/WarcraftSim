using WarcraftSim.Core.Characters;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Core.Stats;
using WarcraftSim.Data.Forever.Shaman;
using System.Text.Json.Serialization;

namespace WarcraftSim.Api.Simulation;

public sealed class EnhancementShamanSimRequest
{
    // Class-wide requests share one engine regardless of the originating preset.
    // Omitted defaults preserve the existing typed/strict compatibility payload.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool UseClassWideTalents { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool UseRaidRotation { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EnhancementRaidEvents? RaidEvents { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? ManualCrowdPummelerAtSeconds { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RaidWindfuryTotem { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? ClassWideRotationPolicy { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? CustomPriority { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ForeverExternalModifierSelection? ExternalModifiers { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ForeverElementalShamanTuning? ClassWideElementalTuning { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ForeverRestorationShamanTuning? ClassWideRestorationTuning { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? ClassWideTargetCount { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public decimal? ClassWideTargetInitialHealthPercent { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public decimal? TargetDistanceYards { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? IncomingDamageSchool { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ShamanClassWideUtilityScenario? UtilityScenario { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool UseManualCombatAssumptions { get; set; }
    public ForeverLevel60BaselineObservation? Level60Baseline { get; set; }
    public bool UseReviewedLevel60Baseline { get; set; }
    public bool UseProvisionalLevel60Baseline { get; set; }
    public int Seed { get; set; } = 130001;
    public decimal DurationSeconds { get; set; } = 120m;
    public bool CaptureTimeline { get; set; } = true;
    public decimal TargetMaximumHealth { get; set; } = 200000m;
    public decimal MaximumHealth { get; set; } = 3500m;
    public decimal TargetArmor { get; set; } = 3500m;
    public decimal WeaponMinDamage { get; set; } = 250m;
    public decimal WeaponMaxDamage { get; set; } = 390m;
    public decimal WeaponSpeedSeconds { get; set; } = 3.6m;
    // Opt-in real dual-wield streams. Existing two-handed requests retain their
    // historical behavior; off-hand starts only with explicit configuration.
    public bool DualWield { get; set; }
    public decimal OffHandWeaponMinDamage { get; set; } = 130m;
    public decimal OffHandWeaponMaxDamage { get; set; } = 200m;
    public decimal OffHandWeaponSpeedSeconds { get; set; } = 2.6m;
    public decimal BaseMeleeHitPercent { get; set; } = 87m;
    public decimal BaseSpellHitPercent { get; set; } = 83m;
    public decimal CriticalChancePercent { get; set; } = 15m;
    public decimal ProvisionalGlancingChancePercent { get; set; } = 24m;
    public CombatUseItemsOptions CombatItems { get; set; } = new();
    // Null preserves legacy Windfury Weapon toggle. Explicit "none" disables
    // all MH imbues; FH/RB/FB use an ordinary cast/aura/GCD.
    public string? MainHandImbue { get; set; }
    public string OffHandImbue { get; set; } = "none";
    public decimal FrostbrandProcChancePercent { get; set; } = 20m; // provisional
    public decimal RockbiterExtraThreatMultiplier { get; set; } // server coefficient unknown
    public bool UseWindfuryWeapon { get; set; } = true;
    public bool UseWindfuryTotem { get; set; } = true;
    public bool UseStoneskinTotem {get;set;}
    public bool UseCallOfAncestors {get;set;}
    public bool UseCallOfSpirits {get;set;}
    public List<string> CallOfAncestorsTotems {get;set;}=[
        "stoneskin-totem","searing-totem",
        "mana-spring-totem","windfury-totem"];
    public List<string> CallOfSpiritsTotems {get;set;}=[
        "strength-of-earth-totem","searing-totem",
        "mana-spring-totem","windfury-totem"];
    public bool UseCallOfElements {get;set;}
    public bool UseTotemicRecall {get;set;}
    public List<string> CallOfElementsTotems {get;set;}=[
        "strength-of-earth-totem","searing-totem",
        "mana-spring-totem","windfury-totem"];
    public bool DeployWindfuryTotem { get; set; } // true: real Mana/GCD/uptime; false: legacy static assumption
    public decimal WindfuryTotemProcChancePercent { get; set; } = 20m;
    public bool UseLightningShield { get; set; }
    public decimal IncomingBossHitDamage { get; set; }
    public decimal IncomingBossSwingSeconds { get; set; } = 4m;
    public decimal LightningShieldInternalCooldownSeconds { get; set; } = 3m; // provisional
    public bool UseStormstrike { get; set; } = true;
    public bool UseRageOfTheFarseer { get; set; } = true;
    public bool UseEarthShock { get; set; } = true;
    public bool UseMaelstromLightningBolt { get; set; } = true;
    public bool UseLightningBoltFiller { get; set; }
    public ForeverEnhancementShamanTalents Talents { get; set; } = new();
    public ForeverEnhancementShamanTuning Tuning { get; set; } = new();
    public CharacterProfile Character { get; set; } = new()
    {
        Name = "Illustrative Enhancement Shaman", ClassKey = "shaman",
        SpecializationKey = "enhancement", Level = 60,
        RulesetKey = "wow-forever",
        BaseStats = new StatCollection { Values = new Dictionary<string, decimal>
        {
            ["strength"] = 155m, ["agility"] = 120m, ["intellect"] = 155m,
            ["attack-power"] = 1000m, ["spell-power"] = 100m,
            ["mp5"] = 15m
        } }
    };
}

public sealed class EnhancementShamanSimResponse
{
    public decimal Dps { get; init; }
    public decimal DamageDone { get; init; }
    public decimal EndingMana { get; init; }
    public decimal MaximumMana { get; init; }
    public decimal MaximumHealth { get; init; }
    public decimal EndingHealth { get; init; }
    public decimal AttackPower { get; init; }
    public decimal SpellPower { get; init; }
    public int WindfuryWeaponProcs { get; init; }
    public int WindfuryWeaponExtraAttacks { get; init; }
    public bool DualWieldActive { get; init; }
    public string ActiveMainHandImbue { get; init; } = "none";
    public string ActiveOffHandImbue { get; init; } = "none";
    public decimal OffHandAutoDamage { get; init; }
    public int WindfuryTotemProcs { get; init; }
    public Dictionary<string, int> CombatItemUses { get; init; } = new();
    public int MaelstromInstantBolts { get; init; }
    public int MaxMaelstromStacks { get; init; }
    public int ImprovedStormstrikeRegenProcs { get; init; }
    public int ImprovedStormstrikeCooldownResets { get; init; }
    public Dictionary<string, decimal> DamageByAbility { get; init; } = new();
    public SimulationRunResult Run { get; init; } = new();
    public List<string> ModelingNotes { get; init; } = [];
}
