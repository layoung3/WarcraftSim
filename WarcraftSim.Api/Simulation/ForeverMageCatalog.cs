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
        // Explicit class allowlists in the pinned Forever database take
        // precedence over inferred compatibility in the older snapshot.
        HashSet<int> excluded = [18762,19982,20006,20082,20505,20530,20536,20556,
            20707,20717,22458,22513,22514,22515,22516,22517,22518,22519,
            22630,22631,22632,219343,277205];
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
            if (item.Id==13937) item.Stats["spell-power"]=90;
            if (item.VerificationStatus is "client" or "observed" &&
                item.Effects is [var effect] && item.AllowedSlots is ["hands"])
            {
                var bonus = effect.Notes switch
                {
                    "Increases the damage absorbed by your Mana Shield by 285." =>
                        ("mage-mana-shield-bonus", 285m),
                    "Gives you a 50% chance to avoid interruption caused by damage while casting Arcane Blast." =>
                        ("mage-arcane-blast-pushback-resistance", 50m),
                    _ => ("", 0m)
                };
                if (bonus is (var stat, > 0m))
                {
                    item.Stats[stat] = bonus.Item2;
                    effect.Kind = "static";
                    effect.ExecutionStatus = "modeled";
                    item.ImplementationStatus = "static";
                }
            }
            if (item.VerificationStatus is "client" or "observed")
            {
                if (item.Id is 11750 or 20035) item.Stats["spell-power"] = 60m;
                ForeverMagePassiveItems.Register(item);
                ForeverMageCasterEquipment.Register(item);
            }
            if (excluded.Contains(item.Id))
            {
                item.ImplementationStatus = "pending";
                item.Notes.Add("WoWSims Forever 7f10bcf class allowlist excludes Mage. Inspection only.");
            }
            document.Items.Add(item);
        }
        // Two later Council / Hyjal records absent from the 71346 index.
        void Hyjal(ForeverEquipmentItem item)
        {
            if (document.Items.Any(i=>i.Id==item.Id)) return;
            item.MageSnapshot=true;
            item.AllowedClasses=["mage"];
            item.SourceBuild="1.60.1.71427";
            item.SourceUrl="https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/assets/database/db.json";
            item.VerificationStatus="client";
            item.SourceStatus="published-mage-client";
            item.ImplementationStatus="static";
            item.DataConfidence="provisional";
            item.RequiredLevel=60;
            item.Quality="epic";
            item.Acquisition="raid";
            document.Items.Add(item);
        }
        Hyjal(new() {
            Id=278454,Name="Astralthorn Dagger",ItemClass="weapon",ItemSubclass="dagger",
            AllowedSlots=["main-hand"],Weapon=new() { Hand="one-hand",Type="dagger",
                MinimumDamage=40,MaximumDamage=76,SpeedSeconds=1.7m },
            Stats=new() { ["stamina"]=6,["spell-power"]=98,["spell-penetration"]=3,
                ["spell-power-vs-elemental"]=28 }
        });
        Hyjal(new() {
            Id=280208,Name="Bracers of the Unmade King",ItemClass="armor",ItemSubclass="cloth",
            AllowedSlots=["wrist"],Stats=new() { ["stamina"]=13,["intellect"]=12,
                ["spell-power"]=18,["spell-penetration"]=3,["armor"]=48 }
        });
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
