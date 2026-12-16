using System.Text.Json;

namespace WarcraftSim.Api.Simulation;

/// <summary>Static Mage simulation slice. This is a provisional simulation scope,
/// independent of reviewed class restriction evidence and legacy manifests.</summary>
internal static class ForeverMageCatalog
{
    public static void Register(ForeverEquipmentCatalogDocument document)
    {
        var assembly = typeof(ForeverMageCatalog).Assembly;
        using var input = assembly.GetManifestResourceStream(assembly.GetManifestResourceNames()
            .Single(x => x.EndsWith("forever-mage-71346.json", StringComparison.Ordinal)))!;
        using var data = JsonDocument.Parse(input);
        var root = data.RootElement;
        var rows = root.GetProperty("items").Deserialize<List<ForeverEquipmentItem>>(JsonSerializerOptions.Web)!;
        var existing = document.Items.ToDictionary(i => i.Id);
        foreach (var item in rows)
        {
            if (existing.TryGetValue(item.Id, out var original))
            {
                original.Acquisition = item.Acquisition;
                continue; // Never replace individually reviewed values or effect links.
            }
            item.MageSnapshot = true;
            item.AllowedClasses = ["mage"];
            item.SourceBuild = root.GetProperty("build").GetString()!;
            item.SourceUrl = $"https://theforeverera.com/data/items/chunk-{item.Id / 2000}.json";
            item.SnapshotDate = root.GetProperty("generatedAt").GetString()!;
            item.SourceStatus = "published-mage-" + item.VerificationStatus;
            item.DataConfidence = "provisional";
            item.ImplementationStatus = item.VerificationStatus is "client" or "observed" &&
                item.Effects.Count == 0 ? "static" : "pending";
            document.Items.Add(item);
        }
        // Source effect.sp is the use spell, not the inventory item ID.
        // These last longer than the 20-minute solo simulation maximum.
        void Oil(int item, int spell, string name, string stat, decimal amount)
        {
            document.Enchants.Add(new ForeverEquipmentEnchant {
                SpellId=spell, Name=name, RequiresWeapon=true, IsTemporary=true,
                DurationSeconds=item==23123 ? 3600 : 1800, AllowedSlots=["main-hand","off-hand"],
                Stats=new() { [stat]=amount }, SourceBuild="1.60.1.71346",
                SourceUrl=$"https://theforeverera.com/data/items/chunk-{item/2000}.json",
                SourceStatus="published-client-tooltip", VerificationStatus="published-forever-tooltip",
                DataConfidence="provisional", ImplementationStatus="static",
                Notes=[$"Item {item}. Only DPS and mana contributions modeled."]
            });
        }
        Oil(20744,25117,"Minor Wizard Oil","spell-power",8);
        Oil(20745,25118,"Minor Mana Oil","mana-per-5",5);
        Oil(20748,25123,"Brilliant Mana Oil","mana-per-5",15);
        Oil(20750,25121,"Wizard Oil","spell-power",24);
        Oil(23123,28898,"Blessed Wizard Oil","spell-power-vs-undead",60);
        ForeverMageGearSets.Register(document);
        var known = document.Sets.Select(s => s.Key).ToHashSet();
        foreach (var item in document.Items.Where(i => i.MageSnapshot && i.SetKey != null))
        {
            if (known.Add(item.SetKey!))
                document.Sets.Add(new ForeverEquipmentSetBonus {
                    Key = item.SetKey!, Name = item.Notes.FirstOrDefault(x => x.Contains(" #")) ?? item.SetKey!,
                    Modeled = false, RequiredPieces = 2, SourceUrl = item.SourceUrl,
                    SourceBuild = item.SourceBuild, ImplementationStatus = "pending",
                    Notes = "Set thresholds unknown. No bonus simulated."
                });
        }
    }
}
