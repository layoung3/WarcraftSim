using WarcraftSim.Core.Characters.Equipment;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

public sealed record BestInSlotResult(List<CharacterEquipmentItem> Items, decimal BaselineDps,
    decimal Dps, decimal? StandardError, int LoadoutsTested, int InvalidLoadouts,
    int EligibleItems, int Iterations, bool BudgetReached);

/// <summary>
/// Bounded, deterministic heuristic. Stat weights only propose trials. The
/// supplied combat simulation alone decides whether a loadout replaces best.
/// </summary>
public static class BestInSlotSearch
{
    private const int Limit = 300;
    private static readonly string[] Slots = ForeverSharedEquipmentResolver.Slots;

    public static BestInSlotResult Run(string classKey, List<CharacterEquipmentItem> equipped,
        IEnumerable<ForeverEquipmentItem> eligible, Func<List<CharacterEquipmentItem>, int, decimal[]> evaluate,
        int iterations, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (iterations is < 1 or > 20 || classKey is not ("mage" or "hunter" or "warlock"))
            throw new ArgumentException("Choose Mage, Hunter or Warlock and 1–20 iterations.");
        var hunter = classKey == "hunter";
        var catalog = ForeverEquipmentCatalog.GetCatalog();
        var pool = eligible.DistinctBy(i => i.Id).OrderBy(i => i.Id).ToArray();
        var known = pool.ToDictionary(i => i.Id);
        foreach (var entry in equipped)
        {
            if (entry.ItemId is not int id || !Slots.Contains(entry.SlotKey))
                throw new ArgumentException("Use catalog gear in standard slots.");
            if (!known.ContainsKey(id)) known.Add(id, ForeverEquipmentCatalog.FindItem(id));
        }
        ForeverEquipmentItem Item(CharacterEquipmentItem entry) => known[entry.ItemId!.Value];

        // Approximate priority for the shortlists, not a stat conversion.
        decimal Weight(string key) => key switch
        {
            "haste-percent" => 10,
            "agility" when hunter => 2.5m,
            "attack-power" or "ranged-attack-power" when hunter => 1,
            "hit-chance-percent" or "attack-critical-chance-percent" when hunter => 18,
            "intellect" => hunter ? .1m : .25m,
            "spirit" or "mp5" or "mana-per-5" => .1m,
            "spell-hit-chance-percent" when !hunter => 12,
            "spell-critical-chance-percent" when !hunter => 10,
            "spell-power" when !hunter => 1,
            "shadow-damage" when classKey == "warlock" => .8m,
            _ when !hunter && key.Contains("spell-power") => .65m,
            _ => 0
        };
        decimal Score(Dictionary<string, decimal> stats) => stats.Sum(s => s.Value * Weight(s.Key));
        var weights = known.Values.ToDictionary(i => i.Id, i => Score(i.Stats) +
            (hunter && i.Weapon is { Hand: "ranged", SpeedSeconds: > 0 } w
                ? 7m * (w.MinimumDamage + w.MaximumDamage) / w.SpeedSeconds : 0));
        var ranked = Slots.ToDictionary(s => s, s => pool.Where(i => i.AllowedSlots.Contains(s))
            .OrderByDescending(i => weights[i.Id]).ToArray());

        var enchants = catalog.Enchants.Where(e => e.Modeled && (!e.IsTemporary || e.DurationSeconds > 0))
            .OrderByDescending(e => Score(e.Stats) + (hunter ? e.WeaponDamageBonus : 0)).ToArray();
        var cache = new Dictionary<(int, string, bool), int[]>();
        int[] Enchants(ForeverEquipmentItem item, string slot, bool temporary)
        {
            var key = (item.Id,slot,temporary);
            if (cache.TryGetValue(key, out var ids)) return ids;
            var options = new List<int>();
            foreach (var e in enchants.Where(e => e.IsTemporary == temporary && e.AllowedSlots.Contains(slot)))
            {
                if (Score(e.Stats) <= 0 && (!hunter || e.WeaponDamageBonus <= 0) &&
                    !(classKey=="mage" && e.SpellId==CasterRevelation.EnchantId)) continue;
                try { ForeverEquipmentCatalog.ValidateEnchantTarget(item, e, slot); }
                catch (ArgumentException) { continue; }
                options.Add(e.SpellId);
            }
            return cache[key] = options.ToArray();
        }
        CharacterEquipmentItem Pick(string slot, ForeverEquipmentItem item) => new()
        {
            SlotKey = slot, ItemId = item.Id,
            EnchantSpellId = Enchants(item, slot, false).Cast<int?>().FirstOrDefault(),
            TemporaryEnchantSpellId = Enchants(item, slot, true).Cast<int?>().FirstOrDefault()
        };

        List<CharacterEquipmentItem> Replace(List<CharacterEquipmentItem> from, params CharacterEquipmentItem[] changes)
        {
            var replaced = changes.Select(c => c.SlotKey).ToHashSet();
            if (changes.Any(c => c.SlotKey == "main-hand" && Item(c).Weapon?.Hand == "two-hand"))
                replaced.Add("off-hand");
            return from.Where(c => !replaced.Contains(c.SlotKey)).Concat(changes).ToList();
        }
        static string Key(List<CharacterEquipmentItem> items) => string.Join("|", items.OrderBy(i => i.SlotKey,
            StringComparer.Ordinal).Select(i => $"{i.SlotKey}/{i.ItemId}/{i.EnchantSpellId}/{i.TemporaryEnchantSpellId}"));

        var best = equipped.ToList();
        var baseline = evaluate(best, iterations);
        var samples = baseline;
        decimal highest = baseline.Average();
        int tested = 1, invalid = 0;
        var seen = new HashSet<string> { Key(best) };
        bool Full() => tested + invalid >= Limit;
        void Try(List<CharacterEquipmentItem> trial)
        {
            token.ThrowIfCancellationRequested();
            if (Full() || !seen.Add(Key(trial))) return;
            // Avoid spending simulations on known pair conflicts. The normal
            // resolver still validates every submitted combination.
            foreach (var pair in new[] { ("finger1","finger2"), ("trinket1","trinket2"), ("main-hand","off-hand") })
                if (trial.FirstOrDefault(c => c.SlotKey == pair.Item1) is { } first &&
                    trial.FirstOrDefault(c => c.SlotKey == pair.Item2) is { } second &&
                    (Conflict(Item(first), Item(second)) || Item(first).Weapon?.Hand == "two-hand"))
                    return;
            try
            {
                var scores = evaluate(trial, iterations);
                var dps = scores.Average();
                tested++;
                if (dps <= highest) return;
                highest = dps;
                samples = scores;
                best = trial;
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException or SimulationEventLimitExceededException)
            {
                invalid++;
            }
        }

        // A high-stat starting point can cross set losses that would stop a
        // single-slot hill climb. Allow a second copy only for non-unique gear.
        bool Conflict(ForeverEquipmentItem a, ForeverEquipmentItem b) =>
            a.UniqueEquipped && a.Id == b.Id ||
            !string.IsNullOrEmpty(a.UniqueEquippedGroup) &&
                string.Equals(a.UniqueEquippedGroup, b.UniqueEquippedGroup, StringComparison.OrdinalIgnoreCase);
        var seed = equipped.ToList();
        foreach (var slot in Slots)
        {
            if (slot == "off-hand" && seed.Any(c => c.SlotKey == "main-hand" && Item(c).Weapon?.Hand == "two-hand"))
                continue;
            var pick = ranked[slot].FirstOrDefault(i => !seed.Any(c => c.SlotKey != slot && Conflict(i, Item(c))));
            if (pick != null) seed = Replace(seed, Pick(slot, pick));
        }
        Try(seed);

        // Price a complete set break against the original equipment as
        // well. A greedy seed may also change unrelated high-value gear.
        foreach (var group in equipped.Where(c => Item(c).SetKey is { Length: > 0 })
                     .GroupBy(c => Item(c).SetKey))
        {
            var alternatives = group.Select(c => (slot: c.SlotKey,
                    item: ranked[c.SlotKey].FirstOrDefault(i => i.SetKey != group.Key)))
                .Where(c => c.item != null).Select(c => Pick(c.slot, c.item!)).ToArray();
            if (alternatives.Length > 1) Try(Replace(equipped, alternatives));
        }

        // For each threshold, start with the lowest estimated opportunity
        // costs. Bundle the pieces even if none improves DPS individually.
        foreach (var set in catalog.Sets.Where(s => s.Modeled).GroupBy(s => s.Key))
        {
            token.ThrowIfCancellationRequested();
            var origin = best;
            var pieces = new List<CharacterEquipmentItem>();
            var candidates = Slots.SelectMany(slot => ranked[slot].Where(i => i.SetKey == set.Key)
                .Select(i => (slot, item: i, cost: (origin.FirstOrDefault(c => c.SlotKey == slot) is { } old
                    ? weights[Item(old).Id] : 0) - weights[i.Id]))).OrderBy(p => p.cost);
            foreach (var p in candidates)
            {
                if (pieces.Any(c => c.SlotKey == p.slot || Conflict(p.item, Item(c)))) continue;
                pieces.Add(Pick(p.slot, p.item));
                if (set.Any(t => t.RequiredPieces == pieces.Count))
                    Try(Replace(origin, pieces.ToArray()));
            }
        }

        void Pairs(string first, string second)
        {
            var origin = best;
            foreach (var a in ranked[first].Where(i => i.Weapon?.Hand != "two-hand").Take(4))
            foreach (var b in ranked[second].Take(4))
            {
                if (Conflict(a, b)) continue;
                Try(Replace(origin, Pick(first, a), Pick(second, b)));
            }
        }
        Pairs("main-hand", "off-hand");
        Pairs("finger1", "finger2");
        Pairs("trinket1", "trinket2");
        foreach (var staff in ranked["main-hand"].Where(i => i.Weapon?.Hand == "two-hand").Take(4))
            Try(Replace(best, Pick("main-hand", staff)));

        // Keep dynamic items and school-specific pieces in contention even
        // when their static weights do not reach the overall top five.
        var dynamicIds = ForeverEquipmentEffectsCatalog.GetCatalog().Effects
            .Where(e => e.Modeled && e.ItemId.HasValue).Select(e => e.ItemId!.Value).ToHashSet();
        foreach (var slot in Slots)
        {
            var items = ranked[slot];
            var shortlist = items.Take(5)
                .Concat(items.Where(i => i.Effects.Count > 0).Take(3))
                .Concat(items.Where(i => i.Stats.ContainsKey(hunter ? "hit-chance-percent" : "spell-hit-chance-percent")).Take(1))
                .Concat(items.OrderByDescending(i => i.Stats.GetValueOrDefault(hunter ? "agility" : "spell-power")).Take(1));
            if (classKey == "mage" || slot is "trinket1" or "trinket2")
                shortlist = shortlist.Concat(items.Where(i => dynamicIds.Contains(i.Id)));
            if (!hunter)
                foreach (var school in new[] { "arcane-spell-power", "fire-spell-power", "frost-spell-power", "shadow-damage" })
                    shortlist = shortlist.Concat(items.Where(i => i.Stats.ContainsKey(school)).Take(1));
            foreach (var i in shortlist.DistinctBy(i => i.Id))
            {
                Try(Replace(best, Pick(slot, i)));
                if (slot == "hands" && !hunter)
                    foreach (var id in Enchants(i, slot, false).Skip(1))
                        Try(Replace(best, new CharacterEquipmentItem { SlotKey = slot, ItemId = i.Id, EnchantSpellId = id }));
            }
        }

        // Reconsider enchants independently so a currently equipped item
        // outside the shortlist can also benefit. Preserve the opposite slot.
        foreach (var c in best.ToArray())
        {
            foreach (bool temporary in new[] { false, true })
            {
                var current = best.Single(x => x.SlotKey == c.SlotKey);
                foreach (var id in Enchants(Item(c), c.SlotKey, temporary).Take(6).Cast<int?>().Append(null))
                {
                    var variant = new CharacterEquipmentItem {
                        SlotKey = c.SlotKey, ItemId = c.ItemId,
                        EnchantSpellId = temporary ? current.EnchantSpellId : id,
                        TemporaryEnchantSpellId = temporary ? id : current.TemporaryEnchantSpellId
                    };
                    Try(Replace(best, variant));
                }
            }
        }
        // A second sweep can replace excess hit after other slots changed.
        foreach (var slot in Slots)
        foreach (var item in ranked[slot].Take(3))
            Try(Replace(best, Pick(slot, item)));

        var initial = baseline.Average();
        return new(best, initial, highest, BulkUpgradeSearch.PairedError(baseline, samples, highest - initial),
            tested, invalid, pool.Length, iterations, Full());
    }
}
