using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Characters.Equipment;
using WarcraftSim.Data.Forever.Hunter;

namespace WarcraftSim.Api.Simulation;

/// <summary>Fixed-position level-60 no-pet Marksmanship preview (no movement/raid buffs).</summary>
public sealed class MarksmanshipHunterSimRequest
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool UseRaidRotation { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int AmmunitionItemId { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int QuiverItemId { get; set; }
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
    public int Seed { get; set; } = 157001;
    // Zero retains immediate impacts for saved historical profiles.
    public decimal ProjectileDistanceYards { get; set; }
    public decimal DurationSeconds { get; set; } = 120m;
    public bool CaptureTimeline { get; set; } = true;
    public decimal TargetMaximumHealth { get; set; } = 1000000m;
    public int AdditionalTargets { get; set; }
    // Optional independent add health for repeatable kill-proc tests. Defaults to boss health.
    public decimal? AdditionalTargetMaximumHealth { get; set; }
    // Optional full priority override; Auto Shot remains its independent swing stream.
    public List<string> CustomPriority { get; set; } = [];
    public bool UseSerpentSting { get; set; } = true;
    public bool UseAimedShot { get; set; } = true;
    public bool UseMultiShot { get; set; } = true;
    public bool UseArcaneShot { get; set; } = true;
    public bool UseSniperShot { get; set; } = true;
    public bool UseRapidFire { get; set; } = true;
    public bool UseAspectOfTheHawk { get; set; } // opt-in, preserves CP166 baseline
    public bool UseVolley { get; set; } // target-set AoE opt-in
    // Explicit proximity/melee scenario for learned off-tree Survival actions.
    // Normal Marksmanship starts in ranged Auto Shot mode.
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
    public decimal? ScriptedParryEverySeconds { get; set; }
    // A living companion prevents Lone Wolf from applying.
    public bool HasPet { get; set; }
    public string PetFamily { get; set; } = "cat";
    // Existing explicit encounter actor ("target" or "add-N").
    public string PetTargetKey { get; set; } = "target";
    public ForeverBeastMasteryHunterTuning PetTuning { get; set; } = new();
    // Actual off-tree BM points, independent from full BM default preset.
    public ForeverBeastMasteryHunterTalents PetTalents { get; set; } = new() {
        Ranks=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase)
    };
    public decimal PetEngagementDelaySeconds { get; set; } = .75m;
    public decimal PetIncomingHitDamage { get; set; }
    public decimal PetIncomingHitEverySeconds { get; set; } = 3m;
    public bool UsePetSpecial { get; set; } = true;
    public bool UsePetBite { get; set; } = true;
    public bool UsePetClaw { get; set; } = true;
    public bool UseRevivePet { get; set; }
    public List<string> PetAbilityPriority { get; set; } = [];
    public ForeverMarksmanshipHunterTalents Talents { get; set; } = new();
    // F3D2 supported off-tree Survival first-tier passive from the unified builder.
    // Other three-tree allocations remain under F3D4.
    public ForeverSurvivalHunterTalents SurvivalTalents { get; set; } = new();
    public bool TargetIsTracked { get; set; } = true; // controlled training-target classification
    public ForeverMarksmanshipHunterTuning Tuning { get; set; } = new();
}

public sealed class MarksmanshipHunterSimResponse
{
    public string Specialization { get; init; } = "marksmanship";
    public decimal Dps { get; init; }
    public decimal DamageDone { get; init; }
    public decimal HunterDamage { get; init; }
    public decimal PetDamage { get; init; }
    public decimal HawkDamage { get; init; }
    public decimal PetThreat { get; init; }
    public decimal PetFocus { get; init; }
    public decimal PetUptimeSeconds { get; init; }
    public bool PetDied { get; init; }
    public decimal EndingMana { get; init; }
    public decimal MaximumMana { get; init; }
    public decimal RangedAttackPower { get; init; }
    public int RapidFireCasts { get; init; }
    public int SerpentStingApplications { get; init; }
    public Dictionary<string, decimal> DamageByAbility { get; init; } = new();
    public Dictionary<string,int> CombatItemUses { get; init; } = new();
    public List<string> CombatItemDecisionReasons { get; init; } = [];
    public SimulationRunResult Run { get; init; } = new();
    // Actual engine-built owner priority, reused by the shared preview endpoint.
    public List<RotationEntry> OwnerPriority { get; init; } = [];
    public List<string> ModelingNotes { get; init; } = [];
}
