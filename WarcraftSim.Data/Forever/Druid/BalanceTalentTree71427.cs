namespace WarcraftSim.Data.Forever.Druid;

/// <summary>Level-60 Balance allocation for build 71427. Utility ranks are
/// legal even when their effect has no target in a solo boss encounter.</summary>
public static class BalanceTalentTree71427
{
    private sealed record Node(int Tier, int MaxRank, string? Parent = null, bool Restoration = false);

    private static readonly Dictionary<string, Node> Nodes = new(StringComparer.Ordinal)
    {
        ["starlight-wrath"] = new(1, 5),
        ["genesis"] = new(1, 5),
        ["moonglow"] = new(2, 3),
        ["moon-and-stars"] = new(2, 2),
        ["natures-majesty"] = new(2, 2),
        ["natures-reach"] = new(2, 2),
        ["improved-entangling-roots"] = new(3, 3),
        ["natures-splendor"] = new(3, 1, "natures-majesty"),
        ["insect-swarm"] = new(4, 1),
        ["vengeance"] = new(4, 5, "moon-and-stars"),
        ["improved-starfire"] = new(4, 2),
        ["overgrowth"] = new(5, 2),
        ["natures-grace"] = new(5, 1),
        ["eclipse"] = new(5, 3),
        ["dreamstate"] = new(6, 5),
        ["moonkin-form"] = new(7, 1),
        ["natures-focus"] = new(1, 5, Restoration: true),
        ["heart-of-the-wild"] = new(1, 5, Restoration: true),
        ["naturalist"] = new(2, 5, Restoration: true),
        ["reflection"] = new(2, 3, Restoration: true),
        ["subtlety"] = new(3, 3, Restoration: true)
    };

    public static ForeverBalanceDruidTalents CreatePreset() => new()
    {
        UseBuild71427 = true,
        BalancePointsSpent = 31,
        RestorationPointsSpent = 0,
        Ranks = new(StringComparer.Ordinal)
        {
            ["starlight-wrath"] = 5, ["genesis"] = 5,
            ["moonglow"] = 3, ["moon-and-stars"] = 2,
            ["natures-majesty"] = 2, ["natures-reach"] = 2,
            ["natures-splendor"] = 1, ["insect-swarm"] = 1, ["vengeance"] = 5,
            ["natures-grace"] = 1, ["eclipse"] = 3, ["moonkin-form"] = 1
        }
    };

    internal static void Validate(ForeverBalanceDruidTalents talents)
    {
        if (talents.FeralPointsSpent != 0)
            throw new ArgumentException("The 71427 Balance profile supports Balance and selected Restoration ranks.");
        foreach (var (key, rank) in talents.Ranks)
        {
            if (!Nodes.TryGetValue(key, out var node) || rank < 0 || rank > node.MaxRank)
                throw new ArgumentException($"Unknown or invalid 71427 Balance rank: {key}={rank}.");
        }
        var restoration = talents.Ranks.Where(pair => Nodes[pair.Key].Restoration).Sum(pair => pair.Value);
        if (restoration != talents.RestorationPointsSpent ||
            talents.Ranks.Values.Sum() - restoration != talents.BalancePointsSpent)
            throw new ArgumentException("Balance and Restoration points must match the ranks in each tree.");
        foreach (var (key, rank) in talents.Ranks)
        {
            if (rank == 0) continue;
            var node = Nodes[key];
            var earlier = talents.Ranks.Where(pair => Nodes[pair.Key].Restoration == node.Restoration &&
                    Nodes[pair.Key].Tier < node.Tier)
                .Sum(pair => pair.Value);
            if (earlier < (node.Tier - 1) * 5)
                throw new ArgumentException($"{key} requires {(node.Tier - 1) * 5} points in earlier tiers.");
            if (node.Parent is { } parent && talents.Rank(parent) != Nodes[parent].MaxRank)
                throw new ArgumentException($"{key} requires all ranks of {parent}.");
        }
    }

    public static decimal EclipseCastReduction(int rank) => rank switch
    {
        0 => 0m, 1 => .17m, 2 => .33m, 3 => .50m,
        _ => throw new ArgumentOutOfRangeException(nameof(rank))
    };

    internal static decimal EclipseWrathCrit(int rank) => rank switch
    {
        0 => 0m, 1 => 7m, 2 => 13m, 3 => 20m,
        _ => throw new ArgumentOutOfRangeException(nameof(rank))
    };
}
