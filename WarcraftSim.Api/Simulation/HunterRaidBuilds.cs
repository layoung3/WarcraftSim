using WarcraftSim.Data.Forever.Hunter;

namespace WarcraftSim.Api.Simulation;

/// <summary>WoWSims Forever 7f10bcf, ui/specs/hunter/dps/builds/{bm,mm,sv}.siml.
/// All three trees travel in Talents.Ranks until the runner splits its private copy.</summary>
public static class HunterRaidBuilds
{
    public static BeastMasteryHunterSimRequest BeastMastery() => new()
    {
        UseRaidRotation = true, DurationSeconds = 180m, TargetMaximumHealth = 10_000_000m,
        ProjectileDistanceYards = 12m, ApplyHuntersMark = true, TargetIsTracked = false,
        UseAspectOfTheHawk = true, UseMultiShot = false, UseIntimidation = false,
        PetEnabled = true, PetFamily = "cat", UsePetSpecial = false,
        PetEngagementDelaySeconds = .49m * 1.3m, // Before Bestial Swiftness.
        Tuning = PetTuning(1.6m),
        Talents = new() { Ranks = Decode("5320001505101251-00530502014") }
    };

    public static MarksmanshipHunterSimRequest Marksmanship() => new()
    {
        UseRaidRotation = true, DurationSeconds = 180m, TargetMaximumHealth = 10_000_000m,
        ProjectileDistanceYards = 12m, ApplyHuntersMark = true, TargetIsTracked = false,
        UseAspectOfTheHawk = true, UseMultiShot = false,
        HasPet = true, PetFamily = "raptor", UsePetSpecial = true,
        PetEngagementDelaySeconds = .49m, PetTuning = PetTuning(2m),
        Tuning = new() { TargetArmor = 3500m, TrueshotAttackPower = 90m, Intellect = 65m },
        Talents = new()
        {
            Ranks = Decode("502-0053552501520051-5"),
            BeastMasteryPointsSpent = 7, MarksmanshipPointsSpent = 39, SurvivalPointsSpent = 5
        }
    };

    public static SurvivalHunterSimRequest Survival() => new()
    {
        UseRaidRotation = true, DurationSeconds = 180m, TargetMaximumHealth = 10_000_000m,
        ProjectileDistanceYards = 12m, ApplyHuntersMark = true, TargetIsTracked = false,
        UseAspectOfTheHawk = true, UseMultiShot = false, UseFireTraps = false, ScriptedAvoidanceEverySeconds = null,
        HasPet = false, CombatMode = "ranged", AdditionalTargets = 0,
        Tuning = new() { TargetArmor = 3500m },
        Talents = new() { Ranks = Decode("3-00510503113-52225303000021004") }
    };

    private static ForeverBeastMasteryHunterTuning PetTuning(decimal speed)
    {
        // EV-0071, level 60. The reference creature budget is split between
        // attack power (30%) and weapon damage at a two-second base speed (70%).
        const decimal dps = 72.54349517822266m;
        return new()
        {
            TargetArmor = 3500m, Intellect = 65m, PetSwingSeconds = speed,
            PetBaseAttackPower = .3m * 14m * dps,
            PetDamageMin = .7m * 2m * .8m * dps, PetDamageMax = .7m * 2m * 1.2m * dps,
            HunterMeleeCriticalPercent = 0m, PetAvoidancePercent = 6.5m, PetAttacksFromBehind = true
        };
    }

    private static Dictionary<string, int> Decode(string allocation)
    {
        string[] trees = ["beast-mastery", "marksmanship", "survival"];
        var ranks = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (tree, digits) in trees.Zip(allocation.Split('-')))
        {
            // The coverage catalog follows the occupied nodes in row-major order.
            var nodes = Hunter70753TalentCoverageCatalog.Talents.Where(t => t.Tree == tree).ToArray();
            for (var i = 0; i < digits.Length; i++)
                if (digits[i] != '0') ranks.Add(nodes[i].Key, digits[i] - '0');
        }
        return ranks;
    }

    public static void Validate(BeastMasteryHunterSimRequest request) => ValidateRanks(request.Talents?.Ranks);

    public static void Validate(SurvivalHunterSimRequest request)
    {
        if (request.PetTalents?.Ranks is not { Count: 0 })
            throw new ArgumentException("Put all Hunter raid ranks in Talents.Ranks.");
        ValidateRanks(request.Talents?.Ranks);
    }

    public static void Validate(MarksmanshipHunterSimRequest request)
    {
        if (request.PetTalents?.Ranks is not { Count: 0 } || request.SurvivalTalents?.Ranks is not { Count: 0 })
            throw new ArgumentException("Put all Hunter raid ranks in Talents.Ranks.");
        var totals = ValidateRanks(request.Talents?.Ranks);
        if (request.Talents!.BeastMasteryPointsSpent != totals.GetValueOrDefault("beast-mastery") ||
            request.Talents.MarksmanshipPointsSpent != totals.GetValueOrDefault("marksmanship") ||
            request.Talents.SurvivalPointsSpent != totals.GetValueOrDefault("survival"))
            throw new ArgumentException("Hunter tree totals must equal the selected ranks.");
    }

    // Check the actual rows before the per-tree spellbooks enforce prerequisite
    // links. Marksmanship's historical aggregate counters alone cannot do this.
    private static Dictionary<string, int> ValidateRanks(Dictionary<string, int>? ranks)
    {
        ArgumentNullException.ThrowIfNull(ranks);
        var nodes = Hunter70753TalentCoverageCatalog.Talents;
        var totals = new Dictionary<string, int>();
        foreach (var (key, rank) in ranks)
        {
            var node = Hunter70753TalentCoverageCatalog.Find(key);
            if (node is null || key != node.Key || rank < 0 || rank > node.MaxRank)
                throw new ArgumentException($"Unknown Hunter talent or invalid rank: {key}={rank}.");
            totals[node.Tree] = totals.GetValueOrDefault(node.Tree) + rank;
        }
        if (totals.Values.Sum() > 51)
            throw new ArgumentException("A level 60 Hunter can spend up to 51 points.");
        foreach (var node in nodes.Where(t => ranks.GetValueOrDefault(t.Key) > 0))
        {
            var earlier = nodes.Where(t => t.Tree == node.Tree && t.Row < node.Row)
                .Sum(t => ranks.GetValueOrDefault(t.Key));
            if (earlier < (node.Row - 1) * 5)
                throw new ArgumentException($"{node.Key} requires {(node.Row - 1) * 5} points in earlier {node.Tree} rows.");
        }
        return totals;
    }
}
