namespace WarcraftSim.Data.Forever.Mage;

/// <summary>Subset of Forever Mage talents that CP132 actually models. Unmodeled
/// filler may be reflected by points spent, without granting phantom benefits.</summary>
public sealed class ForeverMageTalentBuild
{
    public int ArcanePointsSpent { get; set; }
    public int FirePointsSpent { get; set; }
    public int FrostPointsSpent { get; set; }
    public Dictionary<string, int> Ranks { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // 1.60.1.70685 client-tree coordinates from October 28 hotfix.
    // Data used for catalog auditing and migration checks; 1-based row/column.
    public static IReadOnlyDictionary<string,(int Row,int Column)> HotfixPositions {get;} =
        new Dictionary<string,(int Row,int Column)>(StringComparer.OrdinalIgnoreCase) {
            ["improved-channeling"]=(1,2),
            ["arcane-resilience"]=(1,3),
            ["missile-barrage"]=(2,4),
            ["improved-fire-blast"]=(3,4),
            // Forever client/hotfix named talents; positions backed by the
            // October 28–30 build 70685/70707 tree descriptions.
            ["accelerant"]=(1,3),
            ["precision"]=(1,3),
            ["winters-chill"]=(6,3)
        };

    private static readonly Dictionary<string, (string Tree, int Max)> Supported = new(StringComparer.OrdinalIgnoreCase)
    {
        ["arcane-resilience"] = ("arcane",3), ["arcane-subtlety"] = ("arcane",2),
        ["arcane-impact"] = ("arcane",3),
        ["arcane-concentration"] = ("arcane",5), ["arcane-meditation"] = ("arcane",3),
        ["magic-absorption"] = ("arcane",2),
        ["improved-channeling"] = ("arcane",5),
        ["arcane-shielding"] = ("arcane",2),
        ["arcane-mind"] = ("arcane",5), ["arcane-instability"] = ("arcane",3),
        ["arcane-blast"] = ("arcane",1), ["missile-barrage"] = ("arcane",2), ["arcane-wrath"] = ("arcane",1),
        ["presence-of-mind"] = ("arcane",1), ["arcane-power"] = ("arcane",1),
        ["accelerant"] = ("fire",5), ["ignite"] = ("fire",5),
        ["impact"] = ("fire",3),
        ["incineration"] = ("fire",5), ["pyroblast"] = ("fire",1),
        ["heating-up"] = ("fire",1), ["fire-power"] = ("fire",3),
        ["critical-mass"] = ("fire",3), ["combustion"] = ("fire",1),
        ["improved-flamestrike"] = ("fire",3),
        ["master-of-elements"] = ("fire",3),
        ["improved-scorch"] = ("fire",3), ["blast-wave"] = ("fire",1),
        ["burning-soul"] = ("fire",3), ["improved-fire-blast"] = ("fire",2),
        ["precision"] = ("frost",3), ["ice-shards"] = ("frost",5),
        ["frostbite"] = ("frost",3), ["improved-frost-nova"] = ("frost",2),
        ["improved-frostbolt"] = ("frost",5), ["frost-warding"] = ("frost",2),
        ["frost-channeling"] = ("frost",3),
        ["shatter"] = ("frost",3), ["ice-lance"] = ("frost",1),
        ["fingers-of-frost"] = ("frost",2), ["winters-chill"] = ("frost",5),
        ["improved-blizzard"] = ("frost",3), ["permafrost"] = ("frost",3),
        ["improved-cone-of-cold"] = ("frost",3),
        ["cold-snap"] = ("frost",1), ["ice-barrier"] = ("frost",1),
        ["ice-block"] = ("frost",1)
    };
    // Explicitly modeled tier gates; the current tree totals may include
    // source-labelled unmodeled filler, but a talent cannot count its OWN ranks
    // toward points that must precede its unlock.
    private static readonly IReadOnlyDictionary<string,int> EarlierPoints = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase) {
        ["missile-barrage"]=5, ["improved-fire-blast"]=10,
        ["arcane-shielding"]=15, ["magic-absorption"]=5,
        ["arcane-subtlety"]=5,
        ["arcane-meditation"]=15, ["impact"]=5,
        ["presence-of-mind"]=20, ["arcane-power"]=30, ["arcane-wrath"]=15,
        ["burning-soul"]=10, ["blast-wave"]=20, ["improved-scorch"]=15,
        // Heating Up is row 4, gated by Pyroblast and 15 preceding Fire points.
        // https://github.com/wowsims/forever/blob/91da52dadbb1f20782331d737e4e748df5d854c1/ui/sim/talents/trees/mage.json
        ["master-of-elements"]=15, ["heating-up"]=15, ["combustion"]=30,
        ["improved-cone-of-cold"]=20, ["improved-blizzard"]=10,
        ["permafrost"]=10, ["frostbite"]=5, ["improved-frost-nova"]=5, ["shatter"]=15, ["ice-block"]=15,
        ["ice-barrier"]=30, ["cold-snap"]=20, ["fingers-of-frost"]=20
    };
    public static int? RequiredEarlierPoints(string key) => EarlierPoints.TryGetValue(key,out var points)?points:null;
    public static IReadOnlyList<(string Key,string Tree,int MaxRank)> SupportedTalentMetadata =>
        Supported.Select(x=>(x.Key,x.Value.Tree,x.Value.Max)).ToArray();
    // Former request keys are normalized when Validate is called.
    public int Rank(string key)
    {
        if(Ranks is null || key=="arcane-focus")return 0;
        key=key switch {
            "improved-fireball"=>"accelerant",
            "elemental-precision"=>"precision",
            _=>key
        };
        return Ranks.TryGetValue(key,out var rank)?rank:0;
    }

    public void MigrateLegacyRanks()
    {
        if(Ranks is null)return;
        foreach(var (legacy,current) in new[]{
            ("improved-fireball","accelerant"),
            ("elemental-precision","precision")})
        {
            if(!Ranks.Remove(legacy,out var rank))continue;
            Ranks[current]=rank;
        }
        // Arcane Focus was REMOVED in 70685. Never fabricate its hit
        // bonus or assign the old points to another talent implicitly.
        Ranks.Remove("arcane-focus");
    }
    public void Validate(string spec)
    {
        if (spec is not ("arcane" or "fire" or "frost") || Ranks is null ||
            ArcanePointsSpent < 0 || FirePointsSpent < 0 || FrostPointsSpent < 0 ||
            ArcanePointsSpent + FirePointsSpent + FrostPointsSpent > 51)
            throw new ArgumentException("Invalid level-60 Mage talent allocation (maximum 51 points).");
        MigrateLegacyRanks();
        var treeRanks = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, rank) in Ranks)
        {
            if (!Supported.TryGetValue(key, out var info) || rank < 0 || rank > info.Max)
                throw new ArgumentException($"Unsupported/invalid Mage talent: {key}={rank}.");
            treeRanks[info.Tree] = treeRanks.GetValueOrDefault(info.Tree) + rank;
        }
        if (treeRanks.GetValueOrDefault("arcane") > ArcanePointsSpent ||
            treeRanks.GetValueOrDefault("fire") > FirePointsSpent ||
            treeRanks.GetValueOrDefault("frost") > FrostPointsSpent)
            throw new ArgumentException("Mage modeled ranks exceed points spent in a tree.");
        foreach(var (key,required) in EarlierPoints)
        {
            var rank=Rank(key);if(rank<=0)continue;
            var tree=Supported[key].Tree;
            var allocated=tree switch {
                "arcane"=>ArcanePointsSpent,"fire"=>FirePointsSpent,
                "frost"=>FrostPointsSpent,_=>0
            };
            if(allocated-rank<required)
                throw new ArgumentException($"Mage {key} requires {required} points preceding its own ranks in {tree}.");
        }
        if (Rank("missile-barrage") > 0 && ArcanePointsSpent < 6)
            throw new ArgumentException("Build 70685 Missile Barrage requires five earlier Arcane points.");
        if (Rank("improved-fire-blast") > 0 && FirePointsSpent < 11)
            throw new ArgumentException("Build 70685 Improved Fire Blast requires ten earlier Fire points.");
        if (Rank("arcane-shielding") > 0 && ArcanePointsSpent < 16)
            throw new ArgumentException("Arcane Shielding requires fifteen earlier Arcane points.");
        if (Rank("magic-absorption") > 0 && ArcanePointsSpent < 6)
            throw new ArgumentException("Magic Absorption requires five earlier Arcane points.");
        if (Rank("arcane-meditation") > 0 && Rank("arcane-concentration") < 5)
            throw new ArgumentException("Arcane Meditation requires 5/5 Arcane Concentration.");
        if (Rank("presence-of-mind") > 0 && ArcanePointsSpent < 21)
            throw new ArgumentException("Presence of Mind requires 20 earlier Arcane points.");
        if (Rank("arcane-power") > 0 && (ArcanePointsSpent < 31 || Rank("presence-of-mind") == 0))
            throw new ArgumentException("Arcane Power requires Presence of Mind and 30 earlier Arcane points.");
        if (Rank("arcane-wrath") > 0 && (ArcanePointsSpent < 16 || Rank("arcane-blast") == 0))
            throw new ArgumentException("Arcane Wrath requires Arcane Blast and at least 16 Arcane points.");
        if (Rank("burning-soul") > 0 && FirePointsSpent < 11)
            throw new ArgumentException("Burning Soul requires ten earlier Fire points.");
        if (Rank("blast-wave") > 0 && FirePointsSpent < 21)
            throw new ArgumentException("Blast Wave requires 20 earlier Fire points.");
        if (Rank("improved-scorch") > 0 && FirePointsSpent < 16)
            throw new ArgumentException("Improved Scorch requires 15 earlier Fire points.");
        if (Rank("master-of-elements") > 0 && FirePointsSpent < 16)
            throw new ArgumentException("Master of Elements requires 15 earlier Fire points.");
        if (Rank("heating-up") > 0 && Rank("pyroblast") == 0)
            throw new ArgumentException("Heating Up requires Pyroblast.");
        if (Rank("combustion") > 0 && (FirePointsSpent < 31 || Rank("critical-mass") < 3))
            throw new ArgumentException("Combustion requires 3/3 Critical Mass and 31 Fire points.");
        if (Rank("improved-cone-of-cold") > 0 && FrostPointsSpent < 21)
            throw new ArgumentException("Improved Cone of Cold requires 20 earlier Frost points.");
        if (Rank("improved-blizzard") > 0 && FrostPointsSpent < 11)
            throw new ArgumentException("Improved Blizzard requires ten earlier Frost points.");
        if (Rank("permafrost") > 0 && FrostPointsSpent < 11)
            throw new ArgumentException("Permafrost requires ten earlier Frost points.");
        if (Rank("shatter") > 0 && FrostPointsSpent < 16)
            throw new ArgumentException("Shatter requires fifteen earlier Frost points.");
        if (Rank("ice-block") > 0 && FrostPointsSpent < 16)
            throw new ArgumentException("Ice Block requires 15 earlier Frost points.");
        if (Rank("ice-barrier") > 0 && (FrostPointsSpent < 31 || Rank("cold-snap") == 0))
            throw new ArgumentException("Ice Barrier requires Cold Snap and 30 earlier Frost points.");
        if (Rank("cold-snap") > 0 && FrostPointsSpent < 21)
            throw new ArgumentException("Cold Snap requires 20 other Frost points.");
        if (Rank("fingers-of-frost") > 0 && (FrostPointsSpent < 21 || Rank("ice-lance") == 0))
            throw new ArgumentException("Fingers of Frost requires Ice Lance and at least 21 Frost points.");
    }
    public static ForeverMageTalentBuild Default(string spec) => spec switch
    {
        "arcane" => new() { ArcanePointsSpent = 41, FirePointsSpent = 10,
            Ranks = new(StringComparer.OrdinalIgnoreCase) { ["improved-channeling"] = 5,
                ["arcane-impact"] = 3, ["arcane-concentration"] = 5,
                ["arcane-meditation"] = 3, ["arcane-mind"] = 5,
                ["arcane-instability"] = 3, ["arcane-blast"] = 1,
                ["missile-barrage"] = 2, ["arcane-wrath"] = 1,
                ["presence-of-mind"] = 1, ["arcane-power"] = 1, ["accelerant"] = 5 } },
        "fire" => new() { ArcanePointsSpent = 10, FirePointsSpent = 41,
            Ranks = new(StringComparer.OrdinalIgnoreCase) { ["accelerant"] = 5,
                ["ignite"] = 5, ["incineration"] = 4, ["pyroblast"] = 1,
                ["heating-up"] = 1, ["fire-power"] = 3, ["critical-mass"] = 3,
                ["combustion"] = 1 } },
        "frost" => new() { ArcanePointsSpent = 10, FrostPointsSpent = 41,
            Ranks = new(StringComparer.OrdinalIgnoreCase) { ["precision"] = 3,
                ["improved-frostbolt"] = 5,
                ["ice-shards"] = 5, ["frost-channeling"] = 3,
                ["shatter"] = 3, ["ice-lance"] = 1,
                ["fingers-of-frost"] = 2, ["winters-chill"] = 5,
                ["cold-snap"] = 1 } },
        _ => throw new ArgumentException("Unknown Mage specialization",nameof(spec))
    };
}
