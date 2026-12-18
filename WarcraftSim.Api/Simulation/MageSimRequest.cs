using WarcraftSim.Core.Characters;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Core.Stats;
using WarcraftSim.Data.Forever.Mage;

namespace WarcraftSim.Api.Simulation;

public sealed record MagePreparationAction(string Spell, decimal TimeSeconds);

public sealed class MageSimRequest
{
    // CP173 opt-in verified/provisional external buff and target-debuff IDs.
    public ForeverExternalModifierSelection ExternalModifiers { get; set; } = new();
    // Optional direct/provisional naked level-60 observation; never an implicit
    // fallback to unrelated Classic statistics.
    public ForeverLevel60BaselineObservation? Level60Baseline { get; set; }
    public bool UseReviewedLevel60Baseline { get; set; }
    public bool UseProvisionalLevel60Baseline { get; set; } // explicit WoWSims Classic historical proxy; never Forever-verified // fails closed when no approved race/class observation exists
    public bool UseRacialActive { get; set; } // opt in to sourced Orc Blood Fury
    public int Seed { get; set; } = 132001;
    public decimal DurationSeconds { get; set; } = 120m;
    public bool CaptureTimeline { get; set; } = true;
    public string Specialization { get; set; } = "arcane";
    public decimal? InputLatencyMs { get; set; }
    public string ProjectileMode { get; set; } = "logs";
    public decimal ProjectileDistanceYards { get; set; } = 24m;
    public bool TargetHasMana { get; set; }
    public decimal TargetMaximumHealth { get; set; } = 200000m;
    public int AdditionalTargets { get; set; } // fixed explicit AoE target set, no geometry AI
    public decimal MageMaximumHealth { get; set; } = 3000m;
    // Explicit opt-in single incoming attack for defensive/pushback certification.
    public decimal? IncomingDamageAtSeconds { get; set; }
    public decimal IncomingDamageAmount { get; set; }
    public string IncomingDamageSchool { get; set; } = "fire";
    // Marks an explicitly observed fully resisted incoming magical spell.
    // Not a generated/resistance-probability approximation.
    public bool IncomingDamageFullyResisted { get; set; }
    public decimal StartingManaPercent { get; set; } = 100m;
    public decimal BaseSpellHitPercent { get; set; } = 83m;
    public decimal SpellCritPercent { get; set; } = 12m;
    // Opt-in fast Fire filler; customPriority may also select Scorch explicitly.
    public bool UsePresenceOfMind { get; set; } // opt-in to preserve existing default rotation comparisons
    public bool UseArcanePower { get; set; } // opt-in until real-gear rotation pass
    public bool UseArcaneExplosion { get; set; }
    public bool UseBlastWave { get; set; }
    public bool UseFlamestrike { get; set; }
    public bool UseBlizzard { get; set; }
    public bool UseCombustion { get; set; } = true;
    public bool UseConeOfCold { get; set; }
    public bool UseFrostNova { get; set; }
    public bool UseColdSnap { get; set; } = true;
    public bool UseIceBarrier { get; set; }
    public bool UseIceBlock { get; set; }
    /// <summary>Optional learned hardcast timed to finish when the fight starts.</summary>
    // Seconds before pull, 0 disables item 250954. The combat potion lockout
    // applies even when the target is not an elemental.
    public decimal ElementalPurgingPrePullSeconds { get; set; }
    public string? PrePullSpell { get; set; }
    public List<MagePreparationAction> PrePullActions { get; set; } = [];
    public bool UseMageArmor { get; set; }
    public bool UseScorch { get; set; }
    // Deep Fire can maintain Improved Scorch and also use it in every filler slot.
    public bool UseScorchFiller { get; set; }
    public bool UseFrostfireBolt { get; set; }
    public bool UseIgnite { get; set; } = true;
    public bool UseHeatingUp { get; set; } = true;
    // Optional adaptive hybrid priorities. Explicit rotations retain their own order.
    public List<MageManaReturn> RaidManaReturns { get; set; } = [];
    public bool UseRankOneFireball { get; set; }
    public bool FavorArcaneBlast { get; set; }
    public bool FavorWintersChill { get; set; }
    // Close-range Frost can spend a free Barrage before the low-mana threshold.
    public bool UseEarlyFrostBarrage { get; set; }
    public bool UseMissileBarrage { get; set; } = true;
    public bool UseFingersOfFrost { get; set; } = true;
    public bool UseWintersChill { get; set; } = true;
    // Existing exports assume the rank 8 tome. Rank 7 selects the trained spell.
    public int ArcaneMissilesRank { get; set; } = 8;
    public int FrostboltRank { get; set; } = 11;
    public int ArcaneBlastsBeforeRelease { get; set; } = 3; // Historical. 70425 stacks expire after fixed 15s rather than on another spell.
    // A custom priority supersedes the talent-aware default, except configured recovery actions.
    public string RotationPolicy { get; set; } = "adaptive"; // adaptive | legacy
    public List<string> CustomPriority { get; set; } = [];

    // CP132.1: Mage resources and a first real combat potion.
    // No implicit prepared inventory. A conjured Mana Ruby requires explicit selection.
    public CombatUseItemsOptions CombatItems { get; set; } = new();
    public SoloDpsEncounterScript SoloEncounter { get; set; } = new();
    public List<SoloDpsPriorityConditionRule> PriorityConditions { get; set; } = [];
    // User assumption for newly observed adaptive rotation procs. Zero preserves immediate response.
    public int ProcReactionMilliseconds { get; set; }
    public bool PlanWaveMana { get; set; } = true;
    public List<decimal> InnervateAtSeconds { get; set; } = [];
    public int EvocationTicks { get; set; } = 4;
    // A clipped channel may continue briefly past the last full two-second tick.
    public decimal EvocationTailSeconds { get; set; }
    public decimal BerserkingAtSeconds { get; set; }
    public decimal ArcanePowerEarliestSeconds { get; set; }
    public decimal? ReadLeylineAtSeconds { get; set; }
    public List<decimal> BlinkAtSeconds { get; set; } = [];
    // The default reserves the robe for automatic use, false disables it for a replay.
    public bool UseArchmageRobe { get; set; } = true;
    public decimal Trinket1EarliestSeconds { get; set; }
    public decimal Trinket2EarliestSeconds { get; set; }
    public decimal ArchmageRobeEarliestSeconds { get; set; }
    public decimal? EvocationAtSeconds { get; set; }
    public bool UseEvocation { get; set; } = true;
    public decimal EvocationBelowManaPercent { get; set; } = 30m;
    // Legacy compatibility input; shared CombatItems inventory is authoritative.
    // Default must not silently prepare consumables.
    public bool UseMajorManaPotion { get; set; }
    public decimal MajorManaPotionBelowManaPercent { get; set; } = 55m;
    public int MajorManaPotionCharges { get; set; }
    public ForeverMageTalentBuild Talents { get; set; } = ForeverMageTalentBuild.Default("arcane");
    public ForeverMageTuning Tuning { get; set; } = new();
    public CharacterProfile Character { get; set; } = new()
    {
        Name = "Illustrative Mage", RulesetKey = "wow-forever", ClassKey = "mage",
        SpecializationKey = "arcane", Level = 60,
        BaseStats = new StatCollection { Values = new Dictionary<string, decimal>
        { ["intellect"] = 200m, ["spirit"] = 180m,
          ["spell-power"] = 200m, ["mp5"] = 20m } }
    };
    public static MageSimRequest CreatePreset(string spec)
    {
        var r = new MageSimRequest {
            Specialization = spec, Talents = ForeverMageTalentBuild.Default(spec),
            Seed = spec switch { "arcane" => 132001, "fire" => 132002, "frost" => 132003, _ => 132004 }
        };
        r.Character.Name = $"Illustrative {spec} Mage";
        r.Character.SpecializationKey = spec;
        return r;
    }
}
public sealed class MageSimResponse
{
    public string Specialization { get; init; } = "";
    public decimal Dps { get; init; }
    public decimal DamageDone { get; init; }
    public decimal EndingHealth { get; init; }
    public decimal EndingMana { get; init; }
    public decimal MaximumMana { get; init; }
    public decimal SpellPower { get; init; }
    public string ResolvedRotation { get; init; } = "";
    public int MissileBarrageProcs { get; init; }
    public int ClearcastingProcs { get; init; }
    public int ClearcastingConsumed { get; init; }
    public int EvocationCasts { get; init; }
    public Dictionary<string, int> CombatItemUses { get; init; } = new();
    public List<string> CombatItemDecisionReasons { get; init; } = [];
    public int MajorManaPotionUses { get; init; }
    public decimal ManaRestoredByEvocation { get; init; }
    public decimal ManaRestoredByPotions { get; init; }
    public int ArcaneWrathCasts { get; init; }
    public int ArcaneBlastCasts { get; init; }
    public int HeatingUpPyroblasts { get; init; }
    public int FingersOfFrostProcs { get; init; }
    public int FingersOfFrostIceLances { get; init; }
    public decimal IgniteDamage { get; init; }
    public Dictionary<string, decimal> DamageByAbility { get; init; } = new();
    public Dictionary<string, decimal> CooldownsByAbility { get; init; } = new();
    public SimulationRunResult Run { get; init; } = new();
    public List<string> ModelingNotes { get; init; } = [];
}
