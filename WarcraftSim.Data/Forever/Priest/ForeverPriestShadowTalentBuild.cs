namespace WarcraftSim.Data.Forever.Priest;

/// <summary>
/// CP129 explicit Shadow talent subset. Totals include filler talents we have
/// not modeled mechanically; every mechanically modeled rank is validated.
/// </summary>
public sealed class ForeverPriestShadowTalentBuild
{
    public int DisciplinePointsSpent { get; set; } = 10;
    public int HolyPointsSpent { get; set; }
    public int ShadowPointsSpent { get; set; } = 41;
    public Dictionary<string, int> Ranks { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["shadow-focus"] = 5,
        ["spirit-tap"] = 5,
        ["improved-shadow-word-pain"] = 2,
        ["shadow-reach"] = 2,
        ["mind-flay"] = 1,
        ["improved-mind-flay"] = 2,
        ["improved-mind-blast"] = 5,
        ["shadow-weaving"] = 3,
        ["vampiric-embrace"] = 1,
        ["devouring-contagion"] = 2,
        ["early-demise"] = 2,
        ["darkness"] = 5,
        ["shadowform"] = 1
    };

    private static readonly Dictionary<string, int> MaxRanks = new(StringComparer.OrdinalIgnoreCase)
    {
        ["shadow-focus"] = 5, ["spirit-tap"] = 5,
        ["improved-shadow-word-pain"] = 2, ["shadow-reach"] = 2,
        ["mind-flay"] = 1,
        ["improved-mind-flay"] = 2, ["improved-mind-blast"] = 5,
        ["shadow-weaving"] = 3, ["vampiric-embrace"] = 1,
        ["devouring-contagion"] = 2, ["early-demise"] = 2,
        ["darkness"] = 5, ["shadowform"] = 1
    };

    // Pinned Forever Priest trees, commit 1cc5ae1. Only Shadow-relevant effects
    // are consumed in combat. The other ranks count towards legal earlier tiers.
    public static IReadOnlyList<(string Key,string Tree,int MaxRank,int Row,int Column,string? Parent,int ParentRank)> OffTree {get;} =
    [
        ("power-in-light","discipline",5,1,1,null,0),
        ("wand-specialization","discipline",2,1,2,null,0),
        ("twin-disciplines","discipline",5,1,3,null,0),
        ("silent-resolve","discipline",3,2,1,null,0),
        ("holy-precision","discipline",3,2,2,null,0),
        ("mental-strength","discipline",5,2,3,null,0),
        ("martyrdom","discipline",2,2,4,null,0),
        ("mental-agility","discipline",3,3,1,null,0),
        ("inner-focus","discipline",1,3,2,null,0),
        ("improved-power-word-shield","discipline",3,3,3,null,0),
        ("meditation","discipline",3,3,4,null,0),
        ("improved-inner-fire","discipline",3,4,1,null,0),
        ("improved-mana-burn","discipline",2,4,2,null,0),
        ("soul-warding","discipline",1,4,3,"improved-power-word-shield",3),
        ("penance","discipline",1,5,2,null,0),
        ("renewed-hope","discipline",5,5,3,"soul-warding",1),
        ("divine-aegis","discipline",3,6,3,null,0),
        ("power-infusion","discipline",1,7,2,"penance",1),
        ("twilight-focus","holy",3,1,1,null,0),
        ("improved-renew","holy",3,1,2,null,0),
        ("holy-specialization","holy",5,1,3,null,0),
        ("spell-warding","holy",5,2,2,null,0),
        ("divine-fury","holy",5,2,3,null,0),
        ("holy-nova","holy",1,3,1,null,0),
        ("blessed-recovery","holy",3,3,2,null,0),
        ("inspiration","holy",3,3,4,null,0),
        ("holy-reach","holy",2,4,1,null,0),
        ("improved-healing","holy",3,4,2,null,0),
        ("searing-light","holy",2,4,3,"divine-fury",5),
        ("binding-heal","holy",1,4,4,null,0),
        ("litany-of-light","holy",2,5,1,null,0),
        ("spirit-of-redemption","holy",1,5,2,null,0),
        ("spiritual-guidance","holy",5,5,3,null,0),
        ("spiritual-healing","holy",3,6,3,null,0),
        ("prayer-of-mending","holy",1,7,2,"spirit-of-redemption",1),
    ];

    static ForeverPriestShadowTalentBuild()
    {
        foreach(var node in OffTree)MaxRanks.Add(node.Key,node.MaxRank);
    }

    private static string Tree(string key) =>
        OffTree.FirstOrDefault(n=>n.Key.Equals(key,StringComparison.OrdinalIgnoreCase)).Tree ?? "shadow";

    // Declared validation keys, not proof of unrestricted cross-tree execution.
    public static IReadOnlyList<(string Key,string Tree,int MaxRank)> SupportedTalentMetadata =>
        MaxRanks.Select(x=>(x.Key,
            Tree(x.Key),
            x.Value)).ToArray();

    public int Rank(string key) => Ranks.TryGetValue(key, out var value) ? value : 0;

    public void Validate(int level)
    {
        if (level is < 10 or > 60) throw new ArgumentException("Shadow talent preview requires level 10-60.");
        if (DisciplinePointsSpent < 0 || HolyPointsSpent < 0 || ShadowPointsSpent < 0 ||
            DisciplinePointsSpent + HolyPointsSpent + ShadowPointsSpent > level - 9)
            throw new ArgumentException("Shadow talent totals exceed the character level budget.");
        foreach (var (key, ranks) in Ranks)
            if (!MaxRanks.TryGetValue(key, out var cap) || ranks < 0 || ranks > cap)
                throw new ArgumentException($"Invalid or unmodeled Shadow talent rank: {key}={ranks}.");
        var spent=new Dictionary<string,int> {
            ["discipline"]=DisciplinePointsSpent,["holy"]=HolyPointsSpent,["shadow"]=ShadowPointsSpent
        };
        foreach(var group in Ranks.GroupBy(p=>Tree(p.Key)))
            if(group.Sum(p=>p.Value)>spent[group.Key])
                throw new ArgumentException($"Allocated Priest ranks exceed points spent in {group.Key}.");
        foreach(var node in OffTree.Where(n=>Rank(n.Key)>0))
        {
            // Legacy direct requests can declare non-itemized filler. Strict
            // requests separately require every declared point to be named.
            int later=OffTree.Where(n=>n.Tree==node.Tree && n.Row>=node.Row).Sum(n=>Rank(n.Key));
            if(spent[node.Tree]-later<5*(node.Row-1) ||
               node.Parent is not null && Rank(node.Parent)<node.ParentRank)
                throw new ArgumentException($"Missing earlier points or prerequisite for {node.Key}.");
        }
        if (Rank("inner-focus") > 0 && DisciplinePointsSpent < 11 ||
            Rank("penance") > 0 && DisciplinePointsSpent < 21 ||
            Rank("power-infusion") > 0 && (DisciplinePointsSpent < 31 || Rank("penance") == 0) ||
            Rank("mind-flay") > 0 && ShadowPointsSpent < 11 ||
            Rank("improved-mind-flay") > 0 && Rank("mind-flay") == 0 ||
            Rank("vampiric-embrace") > 0 && ShadowPointsSpent < 16 ||
            Rank("shadowform") > 0 && ShadowPointsSpent < 31 ||
            Rank("early-demise") > 0 && ShadowPointsSpent < 26)
            throw new ArgumentException("Shadow talent prerequisite or tree-point milestone is not met.");
    }
}
