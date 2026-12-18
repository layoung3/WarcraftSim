using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Characters.Equipment;
using WarcraftSim.Data.Forever.Hunter;

namespace WarcraftSim.Api.Simulation;

public sealed class BeastMasteryHunterSimRequest
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool UseRaidRotation { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int AmmunitionItemId { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int QuiverItemId { get; set; }
    // WoWSims summon_hawk.go uses 7 AP unarmed, or 14 AP per main-hand DPS.
    internal decimal HawkWeaponAttackPower { get; set; } = 7m;
    public CharacterEquipmentLoadout Equipment { get; set; } = new();
    // Shared CP174 combat-item inventory. Explicit zero quantities do not create items.
    public CombatUseItemsOptions CombatItems { get; set; } = new();
    public SoloDpsEncounterScript SoloEncounter { get; set; } = new();
    public List<SoloDpsPriorityConditionRule> PriorityConditions { get; set; } = [];
    // CP173 opt-in verified/provisional external buff and target-debuff IDs.
    public ForeverExternalModifierSelection ExternalModifiers { get; set; } = new();
    // Optional direct/provisional naked level-60 observation; never an implicit
    // fallback to unrelated Classic statistics.
    public ForeverLevel60BaselineObservation? Level60Baseline { get; set; }
    public bool UseReviewedLevel60Baseline { get; set; }
    public bool UseProvisionalLevel60Baseline { get; set; } // explicit WoWSims Classic historical proxy; never Forever-verified // fails closed when no approved race/class observation exists
    public bool UseRacialActive { get; set; } // opt in to sourced Orc Blood Fury
    public string? Race { get; set; } // opt-in; omitted preserves numeric-only previews
    public int Seed { get; set; } = 163001;
    // Zero retains immediate impacts for saved historical profiles.
    public decimal ProjectileDistanceYards { get; set; }
    public decimal DurationSeconds { get; set; } = 120m;
    public bool CaptureTimeline { get; set; } = true;
    public decimal TargetMaximumHealth { get; set; } = 1000000m;
    public int AdditionalTargets { get; set; }
    public bool PetEnabled { get; set; } = true;
    public string PetFamily { get; set; } = "cat";
    // Explicit tracked target for legally learned off-tree Improved Tracking.
    public bool TargetIsTracked { get; set; } = true;
    public decimal PetEngagementDelaySeconds { get; set; } = .75m;
    public decimal PetUptimePercent { get; set; } = 100m;
    public decimal PetIncomingHitDamage { get; set; }
    public decimal PetIncomingHitEverySeconds { get; set; } = 3m;
    // Optional owner ability priority, independent from pet autocast.
    // Existing cast, target and cooldown conditions are preserved.
    public List<string> CustomPriority { get; set; } = [];
    public bool UsePetSpecial { get; set; } = true;
    // Optional exact pet autocast priority. Empty retains the Focus-reserving default.
    // Available keys are the active family signature, pet-bite and pet-claw.
    public List<string> PetAbilityPriority { get; set; } = [];
    public bool UsePetBite { get; set; } = true;
    public bool UsePetClaw { get; set; } = true;
    public bool UseSerpentSting { get; set; } = true;
    public bool UseAimedShot { get; set; } = true;
    public bool UseMultiShot { get; set; } = true;
    public bool UseArcaneShot { get; set; } = true;
    public bool UseSummonHawk { get; set; } = true;
    public bool UseAspectOfTheHawk {get;set;}
    public bool UseAspectOfTheBeast {get;set;}
    // Explicit melee-engagement scenario; leaves normal ranged BM untouched.
    public bool UseMeleeAuto { get; set; }
    // Shared Survival action package. Placement is not a trigger: ranged
    // targets must explicitly be configured to enter a trap's proximity.
    public bool ApplyHuntersMark { get; set; } // explicit precast target marker
    public bool UseMongooseBite { get; set; } = true;
    public bool UseWingClip { get; set; }
    public bool UseFireTraps { get; set; }
    public bool UseFrostTraps { get; set; }
    public string FireTrapKind { get; set; } = "explosive";
    public string FrostTrapKind { get; set; } = "frost";
    public bool TriggerTraps { get; set; } = true;
    public bool TriggerRangedTraps { get; set; }
    public decimal TrapTriggerDelaySeconds { get; set; } = .25m;
    public bool BossImmuneToRoots { get; set; } = true;
    // Existing Survival coefficient is source-uncertain, never Forever-verified.
    public decimal TrapAttackPowerCoefficient { get; set; } = .10m;
    // Optional deterministic enemy parry fixture. No free reactive grants by default.
    public decimal? ScriptedParryEverySeconds { get; set; }
    public bool UseVolley {get;set;}
    public bool UseRapidFire { get; set; } = true;
    public bool UseBestialWrath { get; set; } = true;
    public bool UseIntimidation { get; set; } = true;
    public bool UseMendPet { get; set; } = true;
    public bool UseRevivePet { get; set; } = false;
    public bool UseAspectOfTheMonkey { get; set; } = false;
    public ForeverBeastMasteryHunterTalents Talents { get; set; } = new();
    public ForeverBeastMasteryHunterTuning Tuning { get; set; } = new();
}

public sealed class BeastMasteryHunterSimResponse
{
    public string Specialization { get; init; } = "beast-mastery";
    public string PetFamily { get; init; } = "cat";
    public decimal HunterDamage { get; init; }
    public decimal PetDamage { get; init; }
    public decimal HawkDamage { get; init; }
    public decimal DamageDone { get; init; }
    public decimal Dps { get; init; }
    public decimal PetDps { get; init; }
    public decimal PetAutoDamage { get; init; }
    public decimal PetSpecialDamage { get; init; }
    public decimal PetThreat { get; init; }
    public decimal HunterThreat { get; init; }
    public decimal PetFocus { get; init; }
    public decimal EndingMana { get; init; }
    public decimal PetActiveSeconds { get; init; }
    public decimal PetInactiveSeconds { get; init; }
    public bool PetDied { get; init; }
    public int PetCriticalHits { get; init; }
    public int PetMisses { get; init; }
    public Dictionary<string,decimal> DamageByAbility { get; init; } = new();
    public Dictionary<string,int> CombatItemUses { get; init; } = new();
    public List<string> CombatItemDecisionReasons { get; init; } = [];
    public SimulationRunResult Run { get; init; } = new();
    // Actual engine-built owner priority, reused by the shared preview endpoint.
    public List<RotationEntry> OwnerPriority { get; init; } = [];
    public List<string> ModelingNotes { get; init; } = [];
}
