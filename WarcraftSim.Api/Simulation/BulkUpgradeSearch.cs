using WarcraftSim.Core.Characters.Equipment;

namespace WarcraftSim.Api.Simulation;

// Source describes availability to this player. It is not a claim about
// the item's drop table and never supplies combat data.
public sealed record UpgradeCandidate(string SlotKey, int ItemId, string Source,
    int? EnchantSpellId = null, int? TemporaryEnchantSpellId = null);
public sealed record UpgradePlan(decimal Dps, decimal Delta, decimal MarginalDelta,
    decimal? StandardError, int[] Changes, string[] RemovedSlots,
    string[] LostBonuses, string[] GainedBonuses);
public sealed record UpgradeResult(int CandidateIndex, string Status, UpgradePlan? Direct,
    UpgradePlan? Recommended, UpgradePlan? Best, string? Error);
public sealed record UpgradeReport(decimal BaselineDps, int Iterations, int LoadoutsTested,
    int InvalidLoadouts, UpgradeResult[] Results);

public sealed class BulkUpgradeSearch(UpgradeCandidate[] candidates, decimal[] baseline)
{
    private readonly decimal baselineDps = baseline.Average();
    private readonly Dictionary<uint, UpgradePlan> plans = [];
    private readonly Dictionary<int, string> errors = [];
    private int invalid;
    private static readonly string[] Sources = ["now", "owned", "dungeon", "raid"];

    // Enumerate exact subsets rather than assuming an individually weak piece
    // can be discarded. A multi-piece transition can restore a set threshold.
    public static List<int[]> Combinations(UpgradeCandidate[] choices, int depth, int iterations,
        CancellationToken token)
    {
        if (choices is not { Length: >= 1 and <= 32 } || depth is < 1 or > 6 ||
            iterations is < 1 or > 100)
            throw new ArgumentException("Choose 1–32 candidates, 1–6 changes and 1–100 iterations.");
        if (choices.Any(c => c is null || !ForeverSharedEquipmentResolver.Slots.Contains(c.SlotKey) ||
                c.ItemId < 1 || c.Source is not ("owned" or "dungeon" or "raid")))
            throw new ArgumentException("Each candidate needs a slot, item ID and owned, dungeon or raid source.");
        var selections = new List<int[]>();
        var path = new List<int>();
        void Visit(int start)
        {
            token.ThrowIfCancellationRequested();
            for (int i = start; i < choices.Length; i++)
            {
                if (path.Any(j => choices[j].SlotKey == choices[i].SlotKey)) continue;
                if ((selections.Count + 2) * iterations > 10000)
                    throw new ArgumentException("Over 10,000 simulations including baseline. Reduce candidates, changes or iterations.");
                path.Add(i);
                selections.Add(path.ToArray());
                if (path.Count < depth) Visit(i + 1);
                path.RemoveAt(path.Count - 1);
            }
        }
        Visit(0);
        return selections;
    }

    public static List<CharacterEquipmentItem> Equip(List<CharacterEquipmentItem> current,
        UpgradeCandidate[] choices, int[] indices, out string[] removed)
    {
        var replacements = indices.Select(i => choices[i]).ToDictionary(c => c.SlotKey);
        var items = current.Where(i => !replacements.ContainsKey(i.SlotKey)).ToList();
        removed = [];
        if (replacements.TryGetValue("main-hand", out var main) &&
            ForeverEquipmentCatalog.FindItem(main.ItemId).Weapon?.Hand == "two-hand" &&
            items.RemoveAll(i => i.SlotKey == "off-hand") > 0)
            removed = ["off-hand"];
        foreach (var c in replacements.Values)
            items.Add(new CharacterEquipmentItem { SlotKey = c.SlotKey, ItemId = c.ItemId,
                EnchantSpellId = c.EnchantSpellId, TemporaryEnchantSpellId = c.TemporaryEnchantSpellId });
        return items;
    }

    private static uint Mask(int[] changes) => changes.Aggregate(0u, (mask, i) => mask | (1u << i));

    public void Reject(int[] changes, string error)
    {
        invalid++;
        if (changes.Length == 1) errors[changes[0]] = error;
    }

    public static string[] ActiveBonuses(IEnumerable<CharacterEquipmentItem> gear)
    {
        var counts = gear.Select(i => ForeverEquipmentCatalog.FindItem(i.ItemId!.Value).SetKey)
            .OfType<string>().CountBy(key => key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(StringComparer.OrdinalIgnoreCase);
        return ForeverEquipmentCatalog.GetCatalog().Sets
            .Where(s => s.Modeled && counts.GetValueOrDefault(s.Key) >= s.RequiredPieces)
            .Select(s => $"{s.Name} ({s.RequiredPieces} pieces)").ToArray();
    }

    internal static decimal? PairedError(decimal[] baseline, decimal[] samples, decimal delta)
    {
        // Paired seeds control for ordinary RNG differences. The standard
        // error describes the sampled difference, not model uncertainty.
        int n = samples.Length;
        var squares = samples.Zip(baseline, (a,b) => a - b - delta).Sum(x => x*x);
        return n < 2 ? null : (decimal)Math.Sqrt((double)(squares / (n * (n-1))));
    }

    public void Record(int[] changes, string[] removed, decimal[] samples,
        string[]? before = null, string[]? after = null)
    {
        var dps = samples.Average();
        var delta = dps - baselineDps;
        decimal? error = PairedError(baseline, samples, delta);
        plans.Add(Mask(changes), new UpgradePlan(dps, delta, 0, error, changes, removed,
            (before ?? []).Except(after ?? []).ToArray(), (after ?? []).Except(before ?? []).ToArray()));
    }

    private UpgradeResult Result(int index)
    {
        uint bit = 1u << index;
        int Tier(UpgradePlan p) => p.Changes.Where(i => i != index)
            .Select(i => Array.IndexOf(Sources, candidates[i].Source)).DefaultIfEmpty(0).Max();

        var choices = new List<UpgradePlan>();
        foreach (var (mask, plan) in plans)
        {
            if ((mask & bit) == 0) continue;
            // A stronger companion can hide a downgrade. Compare against all
            // legal subsets of these same companions without the target.
            decimal alternative = baselineDps;
            uint others = mask ^ bit;
            for (uint subset = others; subset != 0; subset = (subset - 1) & others)
                if (plans.TryGetValue(subset, out var p)) alternative = Math.Max(alternative, p.Dps);
            choices.Add(plan with { MarginalDelta = plan.Dps - alternative });
        }
        var direct = choices.FirstOrDefault(p => p.Changes.Length == 1);
        var best = choices.OrderByDescending(p => p.Dps).ThenBy(p => p.Changes.Length).FirstOrDefault();
        var recommended = choices.Where(p => p.MarginalDelta > 0)
            .OrderBy(Tier).ThenBy(p => p.Changes.Length).ThenByDescending(p => p.Dps).FirstOrDefault();
        var status = recommended != null ? Sources[Tier(recommended)] : best == null ? "invalid" : "hold";
        return new UpgradeResult(index, status, direct, recommended, best, errors.GetValueOrDefault(index));
    }

    public UpgradeReport Report() => new(baselineDps, baseline.Length, plans.Count, invalid,
        Enumerable.Range(0, candidates.Length).Select(Result).ToArray());
}
