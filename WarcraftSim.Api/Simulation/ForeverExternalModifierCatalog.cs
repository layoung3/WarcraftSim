using WarcraftSim.Core.Characters;
using WarcraftSim.Core.Characters.Buffs;
using WarcraftSim.Core.Stats;

namespace WarcraftSim.Api.Simulation;

/// <summary>Opt-in identifiers only. An empty selection changes no legacy simulation.</summary>
public sealed class ForeverExternalModifierSelection
{
    public List<string> Buffs { get; set; }=[];
    public List<string> Consumables { get; set; }=[];
    public List<string> TargetDebuffs { get; set; }=[];
    /// <summary>initial-only preserves each spell's natural lifetime; maintained
    /// reapplies after expiry at no simulated player action or free damage.</summary>
    public string TargetDebuffMode { get; set; } = "initial-only";
}

public sealed record ForeverExternalModifierDefinition(
    string Key,string Name,string Category,int SpellId,int? ItemId,
    int MinimumLevel,decimal DurationSeconds,string ExclusiveGroup,
    string SourceBuild,string SourceUrl,string VerificationStatus,
    Dictionary<string,decimal> Stats)
{
    // Stats remains the standalone total. SharedStats is counted once per group;
    // IndependentStats is the explicit per-item contribution, never a negative offset.
    public string? SharedStatGroup { get; init; }
    public Dictionary<string,decimal> SharedStats { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string,decimal> IndependentStats => Stats
        .Select(x=>new KeyValuePair<string,decimal>(x.Key,x.Value-SharedStats.GetValueOrDefault(x.Key)))
        .Where(x=>x.Value!=0m).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
    public bool Modeled { get; init; }=true;
    public string DataConfidence => VerificationStatus.Contains("reviewed-forever-in-game",StringComparison.OrdinalIgnoreCase)
        ? "verified" : string.IsNullOrWhiteSpace(SourceUrl) ? "unknown" : "provisional";
    public string MechanicalCoverage { get; init; } = "fully-implemented";
    public string ImplementationStatus => Modeled ? MechanicalCoverage : "not-implemented";
    // Independent visual provenance. An artwork reference never upgrades mechanical confidence.
    public string? IconKey => ForeverExternalModifierIconCatalog.Match(this)?.IconKey;
    public string IconSourceStatus => IconKey is null ? "unresolved" : ForeverExternalModifierIconCatalog.VerificationStatus;
    public string? IconSourceUrl => IconKey is null ? null : ForeverExternalModifierIconCatalog.SourceUrl;
    public string? IconSourceCommit => IconKey is null ? null : ForeverExternalModifierIconCatalog.SourceCommit;
}

/// <summary>
/// A small, fully source-labelled working subset of the Forever client modifier
/// vocabulary. Unknown effects are not promoted. Source build is the published
/// tooltip snapshot (70532), not an assertion of independent 70707 hotfix values.
/// </summary>
public static class ForeverExternalModifierCatalog
{
    public const string ElixirCriticalGroup="forever-elixir-critical-chance";
    public const string ElixirCriticalContributor="cp173-shared-elixir-critical-chance";
    public const string ConsumeSource="https://github.com/gunba/wow-forever-sim/blob/1cc5ae1e9abdbf941b7326d2d90421822dce31ba/sim/core/consumes.go";
    public const string ConsumeBuild="historical-simulator-1cc5ae1e9abdbf941b7326d2d90421822dce31ba-client-build-unverified";
    public const string ConsumeStatus="pinned-historical-implementation-parity-provisional";
    private static Dictionary<string,decimal> ElixirCriticalStats()=>Stats(
        ("attack-critical-chance-percent",2m),("spell-critical-chance-percent",2m));
    private const string SpellData="https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go";
    public const string SourceBuild="1.60.1.70532";
    private static Dictionary<string,decimal> Stats(params (string Key,decimal Value)[] values)=>
        values.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
    public static IReadOnlyList<ForeverExternalModifierDefinition> Entries { get; }=[
        // Item 277493 summons a familiar. Its stat aura is provisionally
        // independent of ordinary Intellect scrolls and Arcane Intellect.
        new("scroll-of-cat-familiar","Scroll of Cat Familiar","consumable",1302303,277493,25,
            3600m,"mage-familiar","wowsims-forever-7f10bcf",SpellData,"client-spell-stacking-provisional",
            Stats(("intellect",12m))),
        new("greater-blessing-of-kings","Greater Blessing of Kings","external-buff",25898,null,60,
            3600m,"blessing-of-kings","wowsims-forever-7f10bcf",SpellData,"client-spell-provisional",
            Stats(("kings-percent",10m))),
        new("headmasters-charge","Headmaster's Charge (party)","external-buff",18264,null,1,
            900m,"headmasters-charge","wowsims-forever-7f10bcf",SpellData,"client-spell-provisional",
            Stats(("intellect",20m))),
        new("kreegs-stout-beatdown","Kreeg's Stout Beatdown","consumable",22790,18284,1,
            900m,"stout","wowsims-forever-7f10bcf",SpellData,"client-spell-provisional",
            Stats(("spirit",25m),("intellect",-5m))),
        new("gordok-green-grog","Gordok Green Grog","consumable",22789,18269,1,
            900m,"rum","wowsims-forever-7f10bcf",SpellData,"client-spell-provisional",
            Stats(("stamina",10m))),
        new("arcane-intellect","Arcane Intellect (Rank 5)","external-buff",10157,null,56,
            3600m,"intellect-external",SourceBuild,
            "https://wow-forever.gg/db/spells/10157-arcane-intellect/",
            "published-forever-client-tooltip-provisional",
            Stats(("intellect",31m))),
        new("blessing-of-wisdom","Blessing of Wisdom (36 mana per 5s)","external-buff",19854,null,54,
            300m,"blessing-wisdom","Forever-Ancient-3344",
            "https://forever.warcraftlogs.com/reports/R1c6h7DXPFva8VYx#fight=15&source=3","observed-raid-return",
            Stats(("mp5",36m))),
        new("greater-blessing-of-wisdom","Greater Blessing of Wisdom (36 mana per 5s)","external-buff",25894,null,60,
            900m,"blessing-wisdom","Forever-Ancient-3344",
            "https://forever.warcraftlogs.com/reports/zCygLpmvZ4j18DR9#fight=27&source=13","observed-raid-return",
            Stats(("mp5",36m))),
        new("power-word-fortitude","Power Word: Fortitude (Rank 6)","external-buff",10938,null,60,
            3600m,"stamina-external",SourceBuild,
            "https://wow-forever.gg/db/spells/10938-power-word-fortitude/",
            "published-forever-client-tooltip-provisional",
            Stats(("stamina",70m))),
        new("battle-shout","Battle Shout (Rank 7)","external-buff",25289,null,60,
            180m,"external-melee-ap",SourceBuild,
            "https://wow-forever.gg/db/spells/25289-battle-shout/",
            "published-forever-client-tooltip-provisional",
            Stats(("melee-attack-power",139m))),
        new("blessing-of-might","Blessing of Might (Rank 7)","external-buff",25291,null,60,
            3600m,"external-melee-ap",SourceBuild,
            "https://wow-forever.gg/db/spells/25291-blessing-of-might/",
            "published-forever-client-tooltip-provisional",
            Stats(("melee-attack-power",133m))),
        new("crystal-force","Crystal Force","consumable",15231,11563,1,
            1800m,"crystal-force","1.60.1.71346",
            "https://bindonforever.com/item/11563","client-tooltip-stacking-provisional",
            Stats(("spirit",30m))),
        new("crystal-ward","Crystal Ward","consumable",15233,11564,1,
            1800m,"crystal-ward","1.60.1.71346",
            "https://bindonforever.com/item/11564","client-tooltip-stacking-provisional",
            Stats(("armor",200m))),
        new("mageblood-elixir","Mageblood Elixir","consumable",24363,20007,40,
            3600m,"elixir-mp5","1.60.1.71346",
            "https://bindonforever.com/item/20007","client-tooltip-stacking-provisional",
            Stats(("mp5",12m))) { MechanicalCoverage="partially-implemented" },
        new("arcane-elixir","Arcane Elixir","consumable",11390,9155,37,
            1800m,"elixir-spell-power","1.60.1.71346",
            "https://bindonforever.com/item/9155","client-tooltip-stacking-provisional",
            Stats(("spell-power",20m))),
        new("elixir-of-shadow-power","Elixir of Shadow Power","consumable",11474,9264,40,
            1800m,"elixir-shadow","WarlockSIM-40636fc",
            "https://github.com/xnwlk/WarlockSIM/blob/40636fc/MECHANICS.md","client-tooltip-stacking-provisional",
            Stats(("shadow-damage",40m))) { MechanicalCoverage="partially-implemented" },
        new("elixir-of-fire-power","Elixir of Fire Power","consumable",7844,6373,18,
            1800m,"elixir-fire","1.60.1.71346",
            "https://bindonforever.com/item/6373","client-tooltip-stacking-provisional",
            Stats(("fire-spell-power",10m))) { MechanicalCoverage="partially-implemented" },
        new("elixir-of-frost-power","Elixir of Frost Power","consumable",21920,17708,28,
            1800m,"elixir-frost","1.60.1.71346",
            "https://bindonforever.com/item/17708","client-tooltip-stacking-provisional",
            Stats(("frost-spell-power",15m))) { MechanicalCoverage="partially-implemented" },
        new("juju-guile","Juju Guile","consumable",16327,12458,1,
            1800m,"juju-guile","1.60.1.71346",
            "https://bindonforever.com/item/12458","client-tooltip-stacking-provisional",
            Stats(("intellect",30m))),
        new("juju-power","Juju Power","consumable",16323,12451,1,
            1800m,"juju-power","1.60.1.71346",
            "https://bindonforever.com/item/12451","client-tooltip-stacking-provisional",
            Stats(("strength",30m))),
        new("rumsey-rum-black-label","Rumsey Rum Black Label","consumable",25804,21151,1,
            900m,"rum","1.60.1.71346",
            "https://bindonforever.com/item/21151","client-tooltip-stacking-provisional",
            Stats(("stamina",15m))),
        new("spirit-of-zanza","Spirit of Zanza","consumable",24382,20079,55,
            7200m,"zanza","1.60.1.71346",
            "https://bindonforever.com/item/20079","client-tooltip-stacking-provisional",
            Stats(("spirit",50m),("stamina",50m))),
        new("cerebral-cortex-compound","Cerebral Cortex Compound","consumable",10692,8423,1,
            3600m,"blasted-lands","1.60.1.71346",
            "https://bindonforever.com/item/8423","client-tooltip-stacking-provisional",
            Stats(("intellect",25m))),
        new("gizzard-gum","Gizzard Gum","consumable",10693,8424,1,
            3600m,"blasted-lands","1.60.1.71346",
            "https://bindonforever.com/item/8424","client-tooltip-stacking-provisional",
            Stats(("spirit",25m))),
        new("ground-scorpok-assay","Ground Scorpok Assay","consumable",10669,8412,1,
            3600m,"blasted-lands","1.60.1.71346",
            "https://bindonforever.com/item/8412","client-tooltip-stacking-provisional",
            Stats(("agility",25m))),
        new("lung-juice-cocktail","Lung Juice Cocktail","consumable",10668,8411,1,
            3600m,"blasted-lands","1.60.1.71346",
            "https://bindonforever.com/item/8411","client-tooltip-stacking-provisional",
            Stats(("stamina",25m))),
        new("roids","R.O.I.D.S.","consumable",10667,8410,1,
            3600m,"blasted-lands","1.60.1.71346",
            "https://bindonforever.com/item/8410","client-tooltip-stacking-provisional",
            Stats(("strength",25m))),
        new("minor-arcane-elixir","Minor Arcane Elixir","consumable",1245244,247754,1,
            1800m,"elixir-spell-power","1.60.1.71346",
            "https://bindonforever.com/item/247754","client-tooltip-stacking-provisional",
            Stats(("spell-power",5m))),
        new("lesser-arcane-elixir","Lesser Arcane Elixir","consumable",1250971,250342,25,
            1800m,"elixir-spell-power","1.60.1.71346",
            "https://bindonforever.com/item/250342","client-tooltip-stacking-provisional",
            Stats(("spell-power",15m))),
        new("minor-mageblood-elixir","Minor Mageblood Elixir","consumable",1250942,250339,5,
            1800m,"elixir-mp5","1.60.1.71346",
            "https://bindonforever.com/item/250339","client-tooltip-stacking-provisional",
            Stats(("mp5",3m))) { MechanicalCoverage="partially-implemented" },
        new("lesser-mageblood-elixir","Lesser Mageblood Elixir","consumable",1250944,250340,25,
            1800m,"elixir-mp5","1.60.1.71346",
            "https://bindonforever.com/item/250340","client-tooltip-stacking-provisional",
            Stats(("mp5",6m))) { MechanicalCoverage="partially-implemented" },
        new("elixir-of-sages","Elixir of Sages","consumable",1250941,250338,55,
            1800m,"elixir-spirit-critical","1.60.1.71346",
            "https://bindonforever.com/item/250338","client-tooltip-stacking-provisional",
            Stats(("spirit",25m),("attack-critical-chance-percent",2m),("spell-critical-chance-percent",2m))) { SharedStatGroup=ElixirCriticalGroup,SharedStats=ElixirCriticalStats() },
        new("elixir-of-the-whale","Elixir of the Whale","consumable",1250981,250348,55,
            1800m,"elixir-spirit-critical","1.60.1.71346",
            "https://bindonforever.com/item/250348","client-tooltip-stacking-provisional",
            Stats(("spirit",25m),("attack-critical-chance-percent",2m),("spell-critical-chance-percent",2m))) { SharedStatGroup=ElixirCriticalGroup,SharedStats=ElixirCriticalStats() },
        new("scroll-of-intellect-iv","Scroll of Intellect IV","consumable",12176,10308,50,
            1800m,"scroll-intellect","1.60.1.71346",
            "https://bindonforever.com/item/10308","client-tooltip-stacking-provisional",
            Stats(("intellect",16m))),
        new("scroll-of-spirit-iv","Scroll of Spirit IV","consumable",12177,10306,45,
            1800m,"scroll-spirit","1.60.1.71346",
            "https://bindonforever.com/item/10306","client-tooltip-stacking-provisional",
            Stats(("spirit",15m))),
        new("scroll-of-stamina-iv","Scroll of Stamina IV","consumable",12178,10307,50,
            1800m,"scroll-stamina","1.60.1.71346",
            "https://bindonforever.com/item/10307","client-tooltip-stacking-provisional",
            Stats(("stamina",16m))),
        new("scroll-of-protection-iv","Scroll of Protection IV","consumable",12175,10305,45,
            1800m,"scroll-armor","1.60.1.71346",
            "https://bindonforever.com/item/10305","client-tooltip-stacking-provisional",
            Stats(("armor",240m))),
        new("scroll-of-strength-iv","Scroll of Strength IV","consumable",12179,10310,55,
            1800m,"scroll-strength","1.60.1.71346",
            "https://bindonforever.com/item/10310","client-tooltip-stacking-provisional",
            Stats(("strength",17m))),
        new("scroll-of-agility-iv","Scroll of Agility IV","consumable",12174,10309,55,
            1800m,"scroll-agility","1.60.1.71346",
            "https://bindonforever.com/item/10309","client-tooltip-stacking-provisional",
            Stats(("agility",17m))),
        new("greater-arcane-elixir","Greater Arcane Elixir","consumable",16889,13454,45,
            1800m,"elixir-spell-power",SourceBuild,
            "https://wow-forever.gg/db/spells/16889-greater-arcane-elixir/",
            "published-forever-client-tooltip-provisional",
            Stats(("spell-power",35m))),
        new("elixir-of-the-mongoose","Elixir of the Mongoose","consumable",17538,13452,46,
            1800m,"elixir-agility",ConsumeBuild,
            ConsumeSource,ConsumeStatus,
            Stats(("agility",25m),("attack-critical-chance-percent",2m),("spell-critical-chance-percent",2m)))
            { SharedStatGroup=ElixirCriticalGroup,SharedStats=ElixirCriticalStats() },
        new("flask-of-supreme-power","Flask of Supreme Power","consumable",17628,13512,50,
            7200m,"flask",SourceBuild,
            "https://foreverdb.net/item/13512","published-forever-client-item-tooltip-provisional",
            Stats(("spell-power",150m))),
        new("flask-of-the-titans","Flask of the Titans","consumable",17626,13510,50,
            7200m,"flask",SourceBuild,
            "https://foreverdb.net/item/13510","published-forever-client-item-tooltip-provisional",
            Stats(("health",1200m))),
        new("flask-of-distilled-wisdom","Flask of Distilled Wisdom","consumable",17627,13511,50,
            7200m,"flask",SourceBuild,
            "https://foreverdb.net/item/13511","published-forever-client-item-tooltip-provisional",
            Stats(("mana",2000m))),
        new("elixir-of-the-sages","Elixir of the Sages","consumable",17535,13447,38,
            3600m,"elixir-intellect-spirit",SourceBuild,
            "https://foreverdb.net/item/13447","published-forever-client-item-tooltip-provisional",
            Stats(("intellect",18m),("spirit",18m))),
        new("elixir-of-greater-agility","Elixir of Greater Agility","consumable",11334,9187,38,
            3600m,"elixir-agility",SourceBuild,
            "https://foreverdb.net/item/9187","published-forever-client-item-tooltip-provisional",
            Stats(("agility",25m))),
        new("elixir-of-greater-strength","Elixir of Greater Strength","consumable",11405,9206,48,
            3600m,"elixir-strength",SourceBuild,
            "https://foreverdb.net/item/9206","published-forever-client-item-tooltip-provisional",
            Stats(("strength",25m))),
        new("elixir-of-lesser-fortitude","Elixir of Lesser Fortitude","consumable",3593,3825,25,
            3600m,"elixir-health",SourceBuild,
            "https://foreverdb.net/item/3825","published-forever-client-item-tooltip-provisional",
            Stats(("health",120m))),
        new("grilled-squid","Grilled Squid (Well Fed)","consumable",0,13928,35,
            900m,"well-fed-food",ConsumeBuild,
            ConsumeSource,ConsumeStatus,
            Stats(("attack-critical-chance-percent",1m),("spell-critical-chance-percent",1m))),
        new("nightfin-soup","Nightfin Soup (Well Fed)","consumable",0,13931,35,
            900m,"well-fed-food",SourceBuild,
            "https://foreverdb.net/item/13931","published-item-effect-spell-id-unresolved-provisional",
            Stats(("spell-power",22m))),
        new("runn-tum-tuber-surprise","Runn Tum Tuber Surprise (Well Fed)","consumable",0,18254,35,
            900m,"well-fed-food",SourceBuild,
            "https://foreverdb.net/item/18254","published-item-effect-spell-id-unresolved-provisional",
            Stats(("intellect",15m))),
        new("smoked-desert-dumplings","Smoked Desert Dumplings (Well Fed)","consumable",0,20452,45,
            900m,"well-fed-food",SourceBuild,
            "https://foreverdb.net/item/20452","published-item-effect-spell-id-unresolved-provisional",
            Stats(("strength",20m))),
        new("dirges-chimaerok-chops","Dirge's Kickin' Chimaerok Chops (Well Fed)","consumable",0,21023,45,
            900m,"well-fed-food",SourceBuild,
            "https://foreverdb.net/item/21023","published-item-effect-spell-id-unresolved-provisional",
            Stats(("stamina",25m))),
        new("poached-sunscale-salmon","Poached Sunscale Salmon (Well Fed)","consumable",0,13932,35,
            900m,"well-fed-food","1.60.1.70450",
            "https://foreverdb.net/item/13932",
            "published-forever-beta-guide-provisional",
            Stats(("melee-attack-power",40m),("ranged-attack-power",40m))),
        new("mightfish-steak","Mightfish Steak (Well Fed)","consumable",0,13934,35,
            900m,"well-fed-food","1.60.1.70707",
            "https://www.method.gg/wow-forever/list-of-all-consumables-and-enchants-in-wow-forever",
            "published-forever-beta-guide-provisional",
            Stats(("melee-attack-power",40m),("ranged-attack-power",40m))),
        new("baked-salmon","Baked Salmon (Well Fed)","consumable",0,13935,45,
            900m,"well-fed-food","1.60.1.70450",
            "https://foreverdb.net/item/13935",
            "published-forever-beta-guide-provisional",
            Stats(("spell-power",28m))),
        new("spider-sausage","Spider Sausage (Well Fed)","consumable",0,17222,35,
            900m,"well-fed-food","1.60.1.70707",
            "https://www.method.gg/wow-forever/list-of-all-consumables-and-enchants-in-wow-forever",
            "published-forever-beta-guide-provisional",
            Stats(("stamina",15m))),
        new("savory-turtle-stew","Savory Turtle Stew (Well Fed)","consumable",0,null,45,
            900m,"well-fed-food","1.60.1.70707",
            "https://www.method.gg/wow-forever/list-of-all-consumables-and-enchants-in-wow-forever",
            "published-forever-beta-guide-provisional",
            Stats(("stamina",20m))),
        new("steaming-stag-steak","Steaming Stag Steak (Well Fed)","consumable",0,null,45,
            900m,"well-fed-food","1.60.1.70707",
            "https://www.method.gg/wow-forever/list-of-all-consumables-and-enchants-in-wow-forever",
            "published-forever-beta-guide-provisional",
            Stats(("strength",20m))),
        new("swiftstrike-steak","Swiftstrike Steak (Well Fed)","consumable",0,250072,45,
            900m,"well-fed-food","1.60.1.70338",
            "https://foreverdb.net/item/250072",
            "published-forever-beta-guide-provisional",
            Stats(("agility",20m))),
        new("prehistoric-pulled-raptor","Prehistoric Pulled Raptor (Well Fed)","consumable",0,null,45,
            900m,"well-fed-food","1.60.1.70707",
            "https://www.method.gg/wow-forever/list-of-all-consumables-and-enchants-in-wow-forever",
            "published-forever-beta-guide-provisional",
            Stats(("intellect",20m))),
        new("wicked-smoothie","Wicked Smoothie (Well Fed)","consumable",0,null,45,
            900m,"well-fed-food","1.60.1.70707",
            "https://www.method.gg/wow-forever/list-of-all-consumables-and-enchants-in-wow-forever",
            "published-forever-beta-guide-provisional",
            Stats(("spirit",20m))),
        new("sages-tea","Sage's Tea (Well Fed)","consumable",0,null,45,
            900m,"well-fed-food","1.60.1.70707",
            "https://www.method.gg/wow-forever/list-of-all-consumables-and-enchants-in-wow-forever",
            "published-forever-beta-guide-provisional",
            Stats(("healing-power",44m))),
        new("sunny-tea","Sunny Tea (Well Fed)","consumable",0,null,35,
            900m,"well-fed-food","1.60.1.70707",
            "https://www.method.gg/wow-forever/list-of-all-consumables-and-enchants-in-wow-forever",
            "published-forever-beta-guide-provisional",
            Stats(("healing-power",33m))),
        new("elixir-of-cunning","Elixir of Cunning","consumable",0,250328,55,
            1800m,"elixir-agility","1.60.1.70707",
            "https://foreverdb.net/item/250328",
            "published-forever-beta-guide-provisional",
            Stats(("agility",25m),("intellect",25m))),
        new("elixir-of-ferocity","Elixir of Ferocity","consumable",0,250350,50,
            1800m,"elixir-strength",ConsumeBuild,
            ConsumeSource,ConsumeStatus,
            Stats(("strength",18m),("agility",18m))),
        new("elixir-of-greater-fortitude","Elixir of Greater Fortitude","consumable",0,null,45,
            3600m,"elixir-health","1.60.1.70707",
            "https://www.method.gg/wow-forever/list-of-all-consumables-and-enchants-in-wow-forever",
            "published-forever-beta-guide-provisional",
            Stats(("health",400m))),
        new("elixir-of-greater-spirit","Elixir of Greater Spirit","consumable",0,null,45,
            3600m,"elixir-spirit","1.60.1.70707",
            "https://www.method.gg/wow-forever/list-of-all-consumables-and-enchants-in-wow-forever",
            "published-forever-beta-guide-provisional",
            Stats(("spirit",18m))),
        new("elixir-of-the-grizzly","Elixir of the Grizzly","consumable",0,250351,55,
            1800m,"elixir-strength",ConsumeBuild,
            ConsumeSource,ConsumeStatus,
            Stats(("strength",25m),("attack-critical-chance-percent",2m),("spell-critical-chance-percent",2m)))
            { SharedStatGroup=ElixirCriticalGroup,SharedStats=ElixirCriticalStats() },
        new("elixir-of-the-owl","Elixir of the Owl","consumable",0,250337,55,
            1800m,"elixir-intellect",ConsumeBuild,
            ConsumeSource,ConsumeStatus,
            Stats(("intellect",25m),("attack-critical-chance-percent",2m),("spell-critical-chance-percent",2m)))
            { SharedStatGroup=ElixirCriticalGroup,SharedStats=ElixirCriticalStats() },
        new("elixir-of-the-phalanx","Elixir of the Phalanx","consumable",0,null,55,
            1800m,"elixir-health","1.60.1.70707",
            "https://www.method.gg/wow-forever/list-of-all-consumables-and-enchants-in-wow-forever",
            "published-forever-beta-guide-provisional",
            Stats(("health",400m),("armor",500m))),
        new("greater-mageblood-elixir","Greater Mageblood Elixir","consumable",0,250341,55,
            1800m,"elixir-mp5","1.60.1.70707",
            "https://foreverdb.net/item/250341",
            "published-forever-beta-guide-provisional",
            Stats(("mp5",20m))) { MechanicalCoverage="partially-implemented" },
        new("elixir-of-brute-force","Elixir of Brute Force","consumable",0,13453,45,
            3600m,"elixir-brute","1.60.1.70707",
            "https://foreverdb.net/item/13453",
            "published-forever-beta-guide-provisional",
            Stats(("strength",18m),("stamina",18m))),
        new("elixir-of-greater-intellect","Elixir of Greater Intellect","consumable",0,9179,45,
            3600m,"elixir-intellect",ConsumeBuild,
            ConsumeSource,ConsumeStatus,
            Stats(("intellect",25m))),
        new("elixir-of-greater-defense","Elixir of Greater Defense","consumable",0,null,45,
            3600m,"elixir-armor","1.60.1.70707",
            "https://www.method.gg/wow-forever/list-of-all-consumables-and-enchants-in-wow-forever",
            "published-forever-beta-guide-provisional",
            Stats(("armor",450m))),
        new("distilled-firewater","Distilled Firewater","consumable",0,null,55,
            1800m,"elixir-melee-ap","1.60.1.70707",
            "https://www.method.gg/wow-forever/list-of-all-consumables-and-enchants-in-wow-forever",
            "published-forever-beta-guide-provisional",
            Stats(("melee-attack-power",35m))),
        new("flask-of-chromatic-resistance","Flask of Chromatic Resistance","consumable",0,13513,50,
            7200m,"flask","1.60.1.70707",
            "https://www.method.gg/wow-forever/list-of-all-consumables-and-enchants-in-wow-forever",
            "published-forever-beta-guide-provisional",
            Stats(("arcane-resistance",25m),("fire-resistance",25m),("frost-resistance",25m),("nature-resistance",25m),("shadow-resistance",25m))) { MechanicalCoverage="partially-implemented" },
        new("mark-of-the-wild","Mark of the Wild (Rank 7)","external-buff",9885,null,60,
            3600m,"druid-mark-of-the-wild","1.60.1.70707",
            "https://www.wowhead.com/forever/spell=9885/mark-of-the-wild",
            "published-forever-tooltip-provisional",
            Stats(("strength",16m),("agility",16m),("stamina",16m),
                  ("intellect",16m),("spirit",16m),("armor",385m),
                  ("arcane-resistance",27m),("fire-resistance",27m),
                  ("frost-resistance",27m),("nature-resistance",27m),
                  ("shadow-resistance",27m))) { MechanicalCoverage="partially-implemented" },
        new("curse-of-recklessness","Curse of Recklessness (Forever)","target-debuff",1225841,null,56,
            120m,"external-curse","1.60.1.70707",
            "https://www.wowhead.com/forever/spell=1225841/curse-of-recklessness",
            "published-forever-tooltip-provisional",
            Stats(("armor",-640m)))
            { MechanicalCoverage="partially-implemented" },
        new("faerie-fire-rank4","Faerie Fire (Rank 4)","target-debuff",9907,null,54,
            40m,"external-armor-weakening",SourceBuild,
            "https://wow-forever.gg/db/spells/9907-faerie-fire/",
            "published-forever-client-tooltip-provisional",
            Stats(("armor",-505m))),
        new("judgement-of-wisdom","Judgement of Wisdom (Rank 3)","target-debuff",20355,null,58,
            40m,"external-judgement","1.60.1.71427",
            "https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/buffs/paladin.go",
            "mage-warlock-spell-proc-provisional",
            Stats(("judgement-of-wisdom-mana",59m))) { MechanicalCoverage="partially-implemented" },
        new("curse-of-elements","Curse of the Elements (Rank 4)","target-debuff",1311680,null,50,
            300m,"external-curse",SourceBuild,
            "https://wow-forever.gg/db/spells/1311680-curse-of-the-elements/",
            "published-forever-client-tooltip-provisional",
            Stats(("external-magic-vulnerability-percent",10m),
                ("arcane-resistance",-75m),("fire-resistance",-75m),
                ("frost-resistance",-75m),("nature-resistance",-75m),
                ("shadow-resistance",-75m)))
    ];
    public static ForeverExternalModifierDefinition Find(string key)=>
        Entries.FirstOrDefault(x=>x.Key.Equals(key?.Trim(),StringComparison.OrdinalIgnoreCase))
        ??throw new ArgumentException($"Unknown external modifier '{key}'.");
    public static IReadOnlyList<ForeverExternalModifierDefinition> Resolve(
        ForeverExternalModifierSelection selection,int level,
        decimal? encounterDurationSeconds=null)
    {
        ArgumentNullException.ThrowIfNull(selection);
        if(selection.TargetDebuffMode is not ("initial-only" or "maintained"))
            throw new ArgumentException("Target debuff mode must be initial-only or maintained.");
        if(level is <1 or >60)throw new ArgumentException("Forever level must be between 1 and 60.");
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var groups=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var resolved=new List<ForeverExternalModifierDefinition>();
        void Add(IReadOnlyList<string>? keys,string category)
        {
            if(keys is null)throw new ArgumentException("Modifier selections cannot be null.");
            foreach(var key in keys)
            {
                var effect=Find(key);
                if(effect.Category!=category)
                    throw new ArgumentException($"Modifier '{key}' is not a {category}.");
                if(level<effect.MinimumLevel)
                    throw new ArgumentException($"Modifier '{key}' requires level {effect.MinimumLevel}.");
                // A static pre-pull contributor cannot silently outlive a
                // finite consumable or buff. The separately executed target
                // aura handles its own expiration.
                if(category!="target-debuff" && encounterDurationSeconds.HasValue &&
                   effect.DurationSeconds<encounterDurationSeconds.Value)
                    throw new ArgumentException(
                        $"Modifier '{key}' lasts only {effect.DurationSeconds}s; an external refresh policy is required for a {encounterDurationSeconds.Value}s simulation.");
                if(!seen.Add(effect.Key))
                    throw new ArgumentException($"Duplicate modifier '{effect.Key}'.");
                // Forever 70707 has no TBC Battle/Guardian elixir slots.
                // ExclusiveGroup identifies real effect families (e.g. two
                // agility elixirs), one flask, food, or duplicate class auras;
                // it is NOT an item-use cooldown category.
                // Source: bindonforever.com/articles/can-you-stack-elixirs-wow-forever
                if(!string.IsNullOrEmpty(effect.ExclusiveGroup) &&
                   !groups.Add(effect.ExclusiveGroup))
                    throw new ArgumentException($"Competing modifier group '{effect.ExclusiveGroup}'.");
                resolved.Add(effect);
            }
        }
        Add(selection.Buffs,"external-buff");
        Add(selection.Consumables,"consumable");
        Add(selection.TargetDebuffs,"target-debuff");
        return resolved;
    }

    /// <summary>
    /// Caster self buffs use the existing CharacterBuffStatContributor and the
    /// existing physical/spell derived conversions, not a duplicate formula.
    /// Source attributes are retained as buff:cp173-[key] contributions.
    /// </summary>
    public static CharacterProfile ApplyToProfile(CharacterProfile source,
        ForeverExternalModifierSelection selection,
        decimal? encounterDurationSeconds=null)
    {
        ArgumentNullException.ThrowIfNull(source);
        return ApplyResolvedToProfile(source,Resolve(selection,source.Level,encounterDurationSeconds)
            .Where(x=>x.Category!="target-debuff").Select(x=>(Effect:x,Key:"cp173-"+x.Key)).ToArray());
    }

    // Also used at the controlled legacy Warrior construction boundary. The input
    // definitions are server-owned; arbitrary authored buff values are never rewritten.
    internal static CharacterProfile ApplyResolvedToProfile(CharacterProfile source,
        IReadOnlyList<(ForeverExternalModifierDefinition Effect,string Key)> self)
    {
        if(self.Count==0)return source;
        if (self.Any(x=>x.Effect.Key=="greater-blessing-of-kings") &&
            !string.Equals(source.ClassKey,"mage",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("External Kings is currently supported for Mage only.");
        if (self.Any(x=>x.Effect.ExclusiveGroup=="mage-familiar") &&
            !string.Equals(source.ClassKey,"mage",StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Familiar scrolls require a Mage.");
        var copy=System.Text.Json.JsonSerializer.Deserialize<CharacterProfile>(
            System.Text.Json.JsonSerializer.Serialize(source))
            ?? throw new InvalidOperationException("Character profile source copy failed.");
        var contributions=BuildSelfContributions(self);
        var hasShared=self.Any(x=>x.Effect.SharedStatGroup is not null);
        foreach(var buff in copy.Buffs.Selections.Where(x=>x.IsEnabled))
        {
            var key=(buff.BuffKey??"").Trim();
            var bare=key.StartsWith("cp173-",StringComparison.OrdinalIgnoreCase)?key[6..]:key;
            var known=Entries.FirstOrDefault(x=>x.Key.Equals(bare,StringComparison.OrdinalIgnoreCase));
            if(self.Any(x=>x.Effect.Key.Equals(bare,StringComparison.OrdinalIgnoreCase) ||
                x.Key.Equals(key,StringComparison.OrdinalIgnoreCase)) ||
                hasShared && (key.Equals(ElixirCriticalContributor,StringComparison.OrdinalIgnoreCase) ||
                    known?.SharedStatGroup==ElixirCriticalGroup))
                throw new ArgumentException($"Modifier '{key}' already contributes to this character profile.");
        }
        // Replace inactive exact contributor aliases on the isolated copy, as the
        // prepared-caster path already does. Core contributor keys are trimmed.
        copy.Buffs.Selections.RemoveAll(x=>!x.IsEnabled && contributions.Any(c=>
            c.BuffKey.Equals((x.BuffKey??"").Trim(),StringComparison.OrdinalIgnoreCase)));
        copy.Buffs.Selections.AddRange(contributions);
        return copy;
    }

    internal static IReadOnlyList<CharacterBuffSelection> BuildSelfContributions(
        IReadOnlyList<(ForeverExternalModifierDefinition Effect,string Key)> self)
    {
        // EV-0185 and R-0054: only the strongest contribution to each
        // overlapping stat survives. An overwritten elixir keeps its other
        // components. Break ties by key so attribution survives reordering.
        static bool Competes(ForeverExternalModifierDefinition effect) =>
            effect.ExclusiveGroup.StartsWith("elixir-", StringComparison.Ordinal) ||
            effect.ExclusiveGroup.StartsWith("scroll-", StringComparison.Ordinal) ||
            effect.Key is "juju-power" or "arcane-intellect" or "power-word-fortitude";
        var winners = self.Where(x => Competes(x.Effect))
            .SelectMany(x => x.Effect.IndependentStats.Select(stat =>
                (Stat: stat.Key, stat.Value, Source: x.Effect.Key)))
            .GroupBy(x => x.Stat, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Value)
                .ThenBy(x => x.Source, StringComparer.Ordinal).First().Source,
                StringComparer.OrdinalIgnoreCase);
        var result=new List<CharacterBuffSelection>();
        foreach(var (effect,key) in self)
        {
            if(effect.SharedStatGroup is not null &&
                (effect.SharedStatGroup!=ElixirCriticalGroup || effect.SharedStats.Count!=2 ||
                 ElixirCriticalStats().Any(x=>effect.SharedStats.GetValueOrDefault(x.Key)!=x.Value) ||
                 effect.SharedStats.Any(x=>!effect.Stats.TryGetValue(x.Key,out var total)||total<x.Value)))
                throw new InvalidOperationException($"Invalid shared stat component '{effect.Key}'.");
            if(effect.SharedStatGroup is null && effect.SharedStats.Count!=0)
                throw new InvalidOperationException($"Ungrouped shared stats '{effect.Key}'.");
            var active = effect.IndependentStats;
            if (Competes(effect))
                foreach (var stat in active.Keys.ToArray())
                    if (winners[stat] != effect.Key) active.Remove(stat);
            result.Add(new CharacterBuffSelection { BuffKey=key,Name=effect.Name,
                Stats=new StatCollection { Values=active } });
        }
        var participants=self.Where(x=>x.Effect.SharedStatGroup==ElixirCriticalGroup)
            .Select(x=>x.Effect.Name).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        if(participants.Length>0)
            result.Add(new CharacterBuffSelection { BuffKey=ElixirCriticalContributor,
                Name="Shared elixir critical chance (counted once): "+string.Join(", ",participants),
                Stats=new StatCollection { Values=ElixirCriticalStats() } });
        return result;
    }

    public static Dictionary<string,decimal> SumSelfRawStats(
        ForeverExternalModifierSelection selection,int level,
        decimal? encounterDurationSeconds=null)
    {
        var totals=new Dictionary<string,decimal>(StringComparer.OrdinalIgnoreCase);
        foreach(var source in BuildSelfContributions(Resolve(selection,level,encounterDurationSeconds)
            .Where(x=>x.Category!="target-debuff").Select(x=>(Effect:x,Key:"cp173-"+x.Key)).ToArray()))
            foreach(var (key,value) in source.Stats.Values)
                totals[key]=totals.GetValueOrDefault(key)+value;
        return totals;
    }
}
