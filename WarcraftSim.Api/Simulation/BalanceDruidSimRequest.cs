using WarcraftSim.Core.Characters;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Core.Stats;
using WarcraftSim.Data.Forever.Druid;

namespace WarcraftSim.Api.Simulation;

public sealed class BalanceDruidSimRequest
{
    // Optional observed or explicitly provisional naked level-60 preparation.
    // No baseline selection preserves the historical direct-preview resources.
    public ForeverLevel60BaselineObservation? Level60Baseline {get;set;}
    public bool UseReviewedLevel60Baseline {get;set;}
    public bool UseProvisionalLevel60Baseline {get;set;}
    // Catalog selections are executable only on the explicitly prepared path.
    public ForeverExternalModifierSelection ExternalModifiers {get;set;}=new();
    public int Seed {get;set;}=134001;
    // When populated, these identities replace the permanent secondary targets.
    public List<SoloDpsAddWindow> AddWindows { get; set; } = [];
    public List<RotationPause> RotationPauses { get; set; } = [];
    public List<BossDamageWindow> DamageWindows { get; set; } = [];
    public decimal DurationSeconds {get;set;}=120m;
    public bool CaptureTimeline {get;set;}=true;
    public decimal TargetMaximumHealth {get;set;}=200000m;
    public decimal MaximumHealth {get;set;}=3400m;
    public decimal StartingManaPercent {get;set;}=100m;
    public decimal BaseSpellHitPercent {get;set;}=83m;
    public decimal SpellCritPercent {get;set;}=14m;
    public bool UseMoonfire {get;set;}=true;
    public bool UseInsectSwarm {get;set;}=true;
    public bool UseStarfire {get;set;}=true;
    // Optional single channel at the first legal decision on or after this time.
    public decimal? HurricaneAtSeconds { get; set; }
    public bool UseHurricane {get;set;}=false;
    public bool UseFaerieFire {get;set;}=false;
    public bool UseThorns {get;set;}=false;
    public bool UseInnervate {get;set;}=true;
    // Earliest decision for a self-cast. Automatic threshold is below 40% for current adaptive builds and at or below 35% otherwise.
    public decimal? InnervateAtSeconds {get;set;}
    public bool UseSpiritBasedManaRegen {get;set;}
    public bool MaintainCurseOfElements {get;set;}
    public bool UseBarkskin {get;set;}=false;
    // Explicitly modeled enemies and incoming swings; the default solo preset is unchanged.
    public int AdditionalTargets {get;set;}=0;
    public int HurricaneSecondaryTargetLimit {get;set;}=8;
    public decimal IncomingBossHitDamage {get;set;}=0m;
    public decimal BossSwingIntervalSeconds {get;set;}=3m;
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool UseRaidRotation { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public decimal ProjectileDistanceYards { get; set; }
    public bool UseEclipse {get;set;}=true;
    public bool StarfireOnlyWithEclipse {get;set;}=true;
    // Compare true/false with the same seed. Preserve Wrath Mana across long encounters.
    public bool ConserveManaForEncounter {get;set;}=true;
    // Adaptive is selected whenever the user has not provided a custom priority.
    public string RotationPolicy {get;set;}="adaptive";
    public List<string> CustomPriority {get;set;}=[];
    public bool UseOmenOfClarity {get;set;}=true;
    // Build 71427 uses a 1.5-second reference roll at two procs per minute.
    // Legacy profiles retain their flat 6% default.
    private decimal? _omenChance;
    public decimal OmenProcChancePercent
    {
        get => _omenChance ?? (Talents?.UseBuild71427 == true ? 5m : 6m);
        set => _omenChance = value;
    }
    // Historical default. Prepared callers selecting no potion must set both inventories to zero.
    public int MajorManaPotionCharges {get;set;}=1;
    public decimal MajorManaPotionBelowManaPercent {get;set;}=50m;
    public CombatUseItemsOptions CombatItems {get;set;}=new();
    public ForeverBalanceDruidTalents Talents {get;set;}=new();
    public ForeverBalanceDruidTuning Tuning {get;set;}=new();
    public CharacterProfile Character {get;set;}=new()
    {
        Name="Illustrative Balance Druid",RulesetKey="wow-forever",ClassKey="druid",
        SpecializationKey="balance",Level=60,
        BaseStats=new StatCollection{Values=new Dictionary<string,decimal>
        { ["intellect"]=230m,["spirit"]=190m,["spell-power"]=210m,["mp5"]=20m}}
    };
}
public sealed class BalanceDruidSimResponse
{
    public decimal Dps {get;init;}
    public decimal DamageDone {get;init;}
    public decimal EndingMana {get;init;}
    public decimal MaximumMana {get;init;}
    public decimal MaximumHealth {get;init;}
    public decimal EndingHealth {get;init;}
    public decimal SpellPower {get;init;}
    public string ResolvedRotation {get;init;}="";
    public int OmenProcs {get;init;}
    public int OmenConsumed {get;init;}
    public int NaturesGraceProcs {get;init;}
    public int EclipseChargesGenerated {get;init;}
    public int EclipseEmpoweredStarfires {get;init;}
    public int MaximumEclipseCharges {get;init;}
    public int MajorManaPotionUses {get;init;}
    public Dictionary<string,int> CombatItemUses {get;init;}=new();
    public Dictionary<string,decimal> DamageByAbility {get;init;}=new();
    public SimulationRunResult Run {get;init;}=new();
    public List<string> ModelingNotes {get;init;}=[];
}
