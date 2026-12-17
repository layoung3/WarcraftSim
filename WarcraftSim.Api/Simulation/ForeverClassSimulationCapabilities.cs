namespace WarcraftSim.Api.Simulation;

/// <summary>
/// CP175 Stage A. These are capabilities confirmed in existing running adapters,
/// not promises that an adapter is already compatible with the unified UI.
/// The frontend must use these flags to avoid rendering non-executable controls.
/// </summary>
public sealed record ForeverClassSimulationCapability(
    string ClassKey,
    string[] Specializations,
    string[] Resources,
    bool ExecutesThroughCurrentUnifiedEndpoint,
    bool HasClassTalentValidation,
    bool ExecutesArbitraryCrossTreeModeledTalents,
    bool HasSharedCombatItemProcessor,
    bool HasRotationPreview,
    bool HasExecutableCustomRotation,
    bool HasSeededBatchResults,
    string[] EncounterControls,
    string[] KnownRestrictions);

public static class ForeverClassSimulationCapabilities
{
    private static readonly ForeverClassSimulationCapability[] Catalog =
    [
        new("paladin",["holy","protection","retribution"],["mana","health"],false,true,true,true,true,true,true,
            ["shared-class-build","target","duration","seed","seal","aura","friendly-target","incoming-hits","weapon-shield"],
            ["Paladin executes through /api/forever/shared/class-builds only. The older generate-level60/simulate-level60 typed endpoints do not have a Paladin adapter.",
             "One rank-driven engine handles legal mixed Holy, Protection and Retribution allocations, with bounded friendly-target healing and incoming-hit scenarios. Full raid healing and tank assignment workflows remain separate.",
             "No verified live level-60 Paladin primary-stat baseline is embedded. Historical proxies require explicit opt-in; explicit observations retain their own source record.",
             "Selected effect component coverage, current official overrides, published client values and provisional assumptions are reported independently in the class-build catalog and preparation.",
             "White-hit glancing is omitted: the current Forever damage range lacks qualified evidence. Talent component coverage does not certify the full melee hit table.",
             "Racial combat effects remain unconnected. Unknown item eligibility remains pending; manual budgets do not certify catalog eligibility."]),
        new("mage",["arcane","fire","frost"],["mana"],true,true,false,true,true,true,true,
            ["target","duration","seed","racial-active","spell-cooldown-policy","mana-thresholds"],
            ["Off-tree learned cooldowns run where connected; arbitrary cross-tree executable talent parity is unverified.",
             "Major Mana Potion is scheduled by the shared combat item processor; legacy explicit Mage fields are adapted."]),
        new("warlock",["affliction","demonology","destruction"],["mana","health"],true,true,false,true,true,true,true,
            ["target","duration","seed","racial-active","pet-type","life-tap-policy"],
            ["Life Tap spends real health; external healing is not implicit.",
             "Temporary demon and sacrifice conditions are not yet in a shared encounter schema."]),
        new("hunter",["marksmanship","survival","beast-mastery"],["mana","focus-pet"],true,true,false,true,true,true,true,
            ["target","duration","seed","racial-active","pet-family","pet-enabled","pet-ability-priority","aspect"],
            ["Hunter rotation preview delegates to actual typed runner priority and learned-action validation.",
             "Deep cross-tree passives and encounter utility remain partly modeled; arbitrary legal mixed-tree parity is not yet certified."]),
        new("rogue",["assassination"],["energy","combo-points","health"],true,true,false,false,true,false,false,
            ["target-health","target-armor","target-avoidance","player-maximum-health","starting-energy","duration","seed",
             "dagger-weapon-budgets","weapon-poisons","stealth","positioning","expose-armor"],
            ["Assassination only: partial historical provisional 38/0/0 allocation with 13 unspent; twelve source-backed talent keys, not optimized, a complete build or current-client certification. Combat and Subtlety are unavailable.",
             "Read-only fixed configured priority from the actual BuildRotation path. Combo-point and aura gates apply during combat; auto attacks and poison procs execute separately. No custom priority.",
             "One level-63 target starts at full Health. Target Health and Armor are separate from player baseline Health. Maximum Energy includes Vigor once; starting Energy uses its separate percentage.",
             "Manual weapon damage, speed, hit, crit and ability coefficients remain provisional. Historical metadata and partial mechanics do not certify complete tooltip behavior or utility/PvP dispel effects.",
             "Observed naked Health takes precedence over the manual scenario cap; post-baseline Stamina and flat Health apply once. Without observed Health the cap plus those deltas is provisional.",
             "Catalog equipment and enchants, external modifiers, racial actives, companions, custom priority, scripts, extra targets and batch iterations are unavailable."]),
        new("priest",["shadow"],["mana","health"],true,true,false,true,true,false,true,
            ["target-health","target-initial-health","priest-maximum-health","duration","seed"],
            ["Shadow only: historical provisional starting preset 0/0/36 with 15 unspent; not a complete build or current-client certification.",
             "Fixed toggle-owned rotation only. Discipline and Holy allocations support selected Shadow effects. Penance is allocation-only. Healing actions are unavailable. Spell coefficients, level-63 hit and Priest-specific regeneration remain provisional.",
             "Target initial health percent and manual Priest maximum health are distinct assumptions. Damage is unmitigated.",
             "Static self modifiers, recovery items, reviewed cloth gear and enchants are supported. Target debuffs, racial actives, custom priorities, scripts and extra targets are unavailable."]),
        new("druid",["balance"],["mana","health"],true,true,false,true,true,true,true,
            ["target-health","duration","seed","rotation-policy"],
            ["Balance only: partial historical provisional starting preset: 35/0/0 with 16 unspent, not a complete build or current-client certification.",
             "Omen uses an estimated 20% spell proc rate. Eclipse, spell coefficients and periodic behavior remain provisional. Initial rotation preview is reordered dynamically by combat state.",
             "Fixed level-63 unmitigated target. Reviewed cloth gear, dragonhide wrists, static enchants and static self modifiers are supported.",
             "Racial combat effects, target debuffs, generic scripts and conditional priorities are unavailable."]),
        new("shaman",["elemental"],["mana","health"],true,true,false,true,true,true,true,
            ["target-health","duration","seed","rotation-policy"],
            ["Elemental only: historical provisional 51-rank allocation, not current-client certification.",
             "Fixed level-63 unmitigated target; static self modifiers only. Reviewed cloth gear, Augur belt, bracers and static enchants are supported.",
             "Generic encounter scripts, target debuffs, racial actives and conditional priorities are unavailable.",
             "Health is a manual scenario cap plus provisional baseline deltas unless observed. Legacy and shared potion inventories start empty."]),
        new("warrior",["arms","fury","protection"],["rage","health"],true,true,false,true,true,true,true,
            ["target","duration","seed","stance","starting-rage","boss-attacks","tank-mode","stance-dance","major-cooldowns"],
            ["Warrior uses the shared preparation adapter and the existing seeded Warrior engine; it is not a Mage/Hunter typed runner.",
             "Warrior uses a separate support-effect catalog and gear bridge.",
             "Warrior solo tank nonlethal analysis differs from integrated tank+healer actual death semantics."])
    ];

    // Keep the class-only Shaman contract Elemental-compatible. Callers that
    // selected Enhancement must request its specialization-specific boundary.
    private static readonly ForeverClassSimulationCapability Enhancement = new(
        "shaman",["enhancement"],["mana","health"],true,true,false,true,true,false,false,
        ["target-health","target-armor","player-maximum-health","duration","seed",
         "main-hand-weapon","dual-wield","off-hand-weapon","hand-imbues","ability-toggles"],
        ["Enhancement only: partial historical provisional 0/36/0 allocation with 15 unspent; sixteen source-backed talent keys, including Convection, Concussion, Reverberation and Elemental Devastation in Elemental. Optional 15/36/0 spends all 51 ranks but is not fully modeled, optimized or current-client certified.",
         "Elemental Devastation is a historical provisional conditional proc: owned direct harmful spell criticals grant 3/6/9 melee critical percentage points for 10 seconds. Passive, periodic, channel, imbue, totem, Lightning Shield, Fire Nova and Overload results do not trigger it; precombat stats exclude the temporary bonus.",
         "Read-only initial fixed toggle-driven priority from the actual BuildRotation path; auto attacks, Windfury and combat items execute separately. No custom priority or rotation policy.",
         "One level-63 target starts at full Health. Physical attacks use target Armor; Nature spells remain unmitigated. Weapon damage/speed, hit/crit and imbue assumptions remain manual and provisional; off-hand Windfury is unavailable.",
         "Observed naked Health takes precedence over the manual scenario cap; post-baseline Stamina and flat Health apply once. Without observed Health, the cap plus those deltas is a provisional assumption.",
         "Selected external modifiers, catalog equipment, racial actives, conditional priorities, encounter scripts, extra targets and batch iterations are unavailable."]);

    private static readonly ForeverClassSimulationCapability Feral = new(
        "druid",["feral"],["mana","energy","combo-points","health"],true,true,false,false,false,false,false,
        ["target-health","target-armor","duration","seed","manual-cat-ap","manual-weapon-hit-crit",
         "prowl","positioning","faerie-fire","feral-cooldowns"],
        ["Restricted fixed Cat: fourteen historical source-backed keys and a partial historical-provisional 0/31/5 default allocation, 36 allocated and 15 unspent; legal underallocations are allowed. Not optimized, complete or current-client certified.",
         "Historical embedded primary/resource baseline is required with explicit provisional opt-in, plus separate explicit manual total Cat AP before HOTW/Predatory. No generic Druid AP derivation or arbitrary inline observations.",
         "The read-only character/preview-feral endpoint strictly validates the same allocation and returns historical/manual preparation, abilities and configured priority without simulation. The simulation receipt includes that same preparation and actual input timing. Shared HTTP adds zero input latency; legacy direct HTTP defaults to 80 ms and needs explicit alignment for replay. The generic rotation-preview endpoint remains unavailable; no latency override or custom priority is admitted here.",
         "One full-health level-63 target. No form/target transitions, seeded initial combo maps, adds, incoming attacks, tank effects, Bear utility or Thorns.",
         "No independent primary/resource overrides, catalog equipment/enchants, modifiers, racial effects, combat items, companions or batches. Tauren Endurance is omitted from scenario Health.",
         "Inherited Omen executes a provisional 6% chance and 10-second lockout without a selectable Omen rank. Baseline-versus-talent eligibility remains unresolved; absence from the retained tree does not settle it. Natural Instinct white/periodic critical eligibility remains provisional, with no healing model.",
         "Manual weapon/hit/crit/shift/base-Mana assumptions and existing coefficients remain provisional. Furor is rank zero or five only; Furor and Feral Swiftness are inactive in this scope. Full AP consumers, mixed-form correctness and complete talent effects are not certified."]);

    // Class-only Rogue remains Assassination-compatible; Combat is explicitly selected.
    private static readonly ForeverClassSimulationCapability Combat = new(
        "rogue",["combat"],["energy","combo-points","health"],true,true,false,false,false,false,false,
        ["target-health","target-armor","target-avoidance","player-maximum-health","starting-energy","duration","seed",
         "sword-weapon-budgets","weapon-poisons","stealth","positioning","expose-armor"],
        ["Restricted fixed-sword Combat only: eleven historical source-backed keys and a partial historical-provisional 0/31/0 default allocation, 31 allocated and 20 unspent. Removing Adrenaline Rush yields legal 0/30/0 with 21 unspent; other legal underallocations remain allowed. Not optimized, complete or current-client certified.",
         "The strict character/preview-rogue endpoint returns a flat prepared character preview with configured rotation entries for the same admitted request. The generic rotation-preview endpoint remains unavailable. Initial configured priority does not guarantee immediate ability eligibility or later costs; Flawless Execution dynamically changes Eviscerate cost. No custom priority.",
         "One full-health level-63 target; fixed sword/sword weapons with bothWeaponsDaggers=false, no adds, incoming attacks or utility. Maximum Energy is 100; starting Energy uses its separate percentage. Target Health and Armor are separate from player Health.",
         "Lightning Reflexes is inactive without incoming attacks; Puncturing Wounds is inactive because neither Backstab nor Mutilate executes. Endurance is inactive without Sprint/Evasion utility: source cooldown reductions are 30/60 percent, legacy runtime retains 10/20 percent; no Endurance mechanical correctness is claimed. Blade Flurry haste executes but cleave is inactive against one target.",
         "Dual Wield Specialization off-hand penalty/AP composition, Hack and Slash proc eligibility/order/AP, fixed priority, weapon/ability coefficients, hit/crit/armor and manual tuning remain provisional. Precision has a strict historical cap of 3 over the unchanged legacy cap of 5; raw preview hit/crit is not final roll chance and the existing resolver applies Precision.",
         "Observed baseline Health overrides fallback Health; primary/AP/Health contributions are not applied twice. Without observed Health, fallback Health plus baseline deltas remains provisional. Pinned historical source is decoded tool content, not independently acquired raw bytes or a verified Git blob; full-parent rank gating is the existing local convention.",
         "Catalog equipment and enchants, external modifiers, generic talent/buff selections, racial actives, companions, custom priorities, encounter scripts and batch iterations are unavailable."]);

    public static IReadOnlyList<ForeverClassSimulationCapability> SpecializationOverrides => [Enhancement,Feral,Combat];
    public static IReadOnlyList<ForeverClassSimulationCapability> All => Catalog;
    public static ForeverClassSimulationCapability Get(string? classKey, string? specialization=null)
    {
        var capability=Catalog.FirstOrDefault(x=>string.Equals(x.ClassKey,classKey,
            StringComparison.OrdinalIgnoreCase)) ??
            throw new ArgumentException($"Unsupported shared level-60 class: '{classKey}'.");
        if(string.IsNullOrWhiteSpace(specialization))return capability;
        if(string.Equals(classKey,"shaman",StringComparison.OrdinalIgnoreCase) &&
           string.Equals(specialization,"enhancement",StringComparison.OrdinalIgnoreCase))return Enhancement;
        if(string.Equals(classKey,"druid",StringComparison.OrdinalIgnoreCase) &&
           string.Equals(specialization,"feral",StringComparison.OrdinalIgnoreCase))return Feral;
        if(string.Equals(classKey,"rogue",StringComparison.OrdinalIgnoreCase) &&
           string.Equals(specialization,"combat",StringComparison.OrdinalIgnoreCase))return Combat;
        if(!capability.Specializations.Contains(specialization,StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException($"Unsupported {classKey} starting specialization '{specialization}'.");
        return capability;
    }
}
