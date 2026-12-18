using WarcraftSim.Data.Forever.Priest;

namespace WarcraftSim.Api.Simulation;

/// <summary>WoWSims Forever 7f10bcf, ui/specs/priest/dps/defaults.siml.
/// The legacy preview uses a different, partial allocation with unnamed points.</summary>
public static class ShadowPriestRaidBuild
{
    public static ShadowPriestSimRequest Create()
    {
        var request = new ShadowPriestSimRequest
        {
            UseRaidRotation = true, DurationSeconds = 180m, TargetMaximumHealth = 10_000_000m,
            UseInnerFocus = true, UseVampiricEmbrace = false, UseShadowWordDeathOnCooldown = true,
            MaintainCurseOfElements = true,
            Talents = new()
            {
                DisciplinePointsSpent = 14, HolyPointsSpent = 3, ShadowPointsSpent = 34,
                Ranks = new()
                {
                    ["twin-disciplines"] = 5, ["silent-resolve"] = 3, ["mental-strength"] = 2,
                    ["inner-focus"] = 1, ["meditation"] = 3, ["twilight-focus"] = 3,
                    ["shadow-focus"] = 5, ["improved-mind-blast"] = 4, ["improved-shadow-word-pain"] = 2,
                    ["shadow-reach"] = 2, ["mind-flay"] = 1, ["improved-mind-flay"] = 2,
                    ["dark-inspiration"] = 5, ["vampiric-embrace"] = 1, ["shadow-weaving"] = 3,
                    ["silence"] = 1, ["devouring-contagion"] = 2, ["darkness"] = 5, ["shadowform"] = 1
                }
            }
        };
        request.Character.Name = "Shadow Priest (14/3/34)";
        request.Character.Race = "human";
        request.Character.BaseStats.Values = new()
        {
            ["intellect"] = 330, ["spirit"] = 200, ["mana"] = -20, ["spell-power"] = 700,
            ["mp5"] = 100, ["hit-rating"] = 100, ["critical-strike-rating"] = 42
        };
        return request;
    }

    // Row order and caps follow ui/sim/talents/trees/priest.json. Only nodes
    // supported by this single-target rotation can be allocated here.
    private static readonly (string Key, int Cap)[][][] Trees =
    [
        [
            [("twin-disciplines", 5)],
            [("silent-resolve", 3), ("mental-strength", 5)],
            [("inner-focus", 1), ("meditation", 3)]
        ],
        [[("twilight-focus", 3)]],
        [
            [("shadow-focus", 5), ("blackout", 5), ("spirit-tap", 5)],
            [("improved-mind-blast", 5), ("improved-shadow-word-pain", 2), ("shadow-reach", 2)],
            [("mind-flay", 1), ("improved-mind-flay", 2)],
            [("dark-inspiration", 5), ("vampiric-embrace", 1), ("shadow-weaving", 3)],
            [("silence", 1), ("devouring-contagion", 2)],
            [("early-demise", 2), ("darkness", 5)],
            [("shadowform", 1)]
        ]
    ];

    public static void Validate(ForeverPriestShadowTalentBuild talents)
    {
        var counts = new[] { talents.DisciplinePointsSpent, talents.HolyPointsSpent, talents.ShadowPointsSpent };
        var remaining = new Dictionary<string, int>(talents.Ranks, StringComparer.Ordinal);
        for (int tree = 0; tree < Trees.Length; tree++)
        {
            int points = 0;
            for (int row = 0; row < Trees[tree].Length; row++)
            {
                var unlocked = points >= row * 5;
                foreach (var (key, cap) in Trees[tree][row])
                {
                    if (!remaining.Remove(key, out var rank)) continue;
                    if (rank < 0 || rank > cap || (rank > 0 && !unlocked))
                        throw new ArgumentException($"Invalid rank or locked row for {key}.");
                    points += rank;
                }
            }
            if (points != counts[tree]) throw new ArgumentException("Priest tree totals must match selected ranks.");
        }
        if (remaining.Count != 0 || counts.Sum() != 51)
            throw new ArgumentException("A Shadow raid build requires 51 supported talent ranks.");
        if (talents.Rank("improved-mind-flay") > 0 && talents.Rank("mind-flay") == 0 ||
            talents.Rank("shadowform") > 0 && talents.Rank("vampiric-embrace") == 0)
            throw new ArgumentException("Missing required Shadow talent prerequisite.");
    }
}
