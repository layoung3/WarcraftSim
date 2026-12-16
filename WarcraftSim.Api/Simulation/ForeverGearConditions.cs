using WarcraftSim.Core.Characters.Equipment;
using WarcraftSim.Core.Stats;

namespace WarcraftSim.Api.Simulation;

internal static class ForeverGearConditions
{
    private static bool Match(string? required, string? actual) =>
        string.IsNullOrWhiteSpace(required) ||
        string.Equals(required.Trim(),actual?.Trim(),StringComparison.OrdinalIgnoreCase);

    private static bool EnemyMatches(string required,string actual)
    {
        if (Match(required,actual)) return true;
        var parent=actual?.Trim().ToLowerInvariant() switch {
            "satyr"=>"demon", "dinosaur" or "swine"=>"beast",
            "dwarf" or "furbolg" or "gnome" or "murloc" or "naga" or "ogre" or "orc" or
                "troll" or "worgen" or "elf"=>"humanoid",
            _=>""
        };
        return Match(required,parent);
    }

    // Published aggregate rows already include the full conditional amount.
    // Split it out once at ingestion, never during a simulation.
    public static void SplitBiomeStats(ForeverEquipmentCatalogDocument document)
    {
        foreach(var item in document.Items.Where(i=>i.MageSnapshot))
        {
            // Client build 71427. Both quest rewards share one unique-equipped category.
            if(item.Id is 13209 or 19812)
            {
                item.UniqueEquippedGroup="Trinket of the Dawn";
                item.Acquisition="quest";
                item.Notes.Add("The Active Agent quest reward. Scourgestone acquisition has no DPS effect.");
            }
            if(item.Id==12846)
                item.Notes.Add("Argent Dawn service badge. No combat bonus.");
            if(item.Id==270225)
            {
                item.UniqueEquipped=true;
                item.Acquisition="quest";
                item.Notes.Add("0.5% crit confirmed in build 71427. https://foreverchanges.pro/item/270225/jewel-of-the-guard-captain");
            }
            var (key,normal,extra,zone)=item.Id switch {
                12930=>("spell-power",15,15,"marsh"),
                270225 or 270276=>("spell-power",8,16,"forest"),
                21565=>("spell-penetration",3,7,"forest"),
                21566=>("spell-penetration",2,4,"forest"),
                271903 or 272061=>("mana-per-5",5,10,"forest"),
                271905 or 272059=>("mana-per-5",3,6,"forest"),
                13209=>("attack-power-vs-undead",78,0,""),
                19812=>("spell-power-vs-undead",46,0,""),
                _=>("",0,0,"")
            };
            if (key.Length==0) continue;
            item.Stats[key]=normal;
            if(extra>0) item.Stats[$"{key}-in-{zone}"]=extra;
            item.Notes.Add($"Conditional values from https://bindonforever.com/item/{item.Id}");
        }
    }

    public static void ResolveBiome(StatCollection stats,string biome)
    {
        biome=biome?.Trim().ToLowerInvariant() switch {
            "grassland"=>"forest","swamp"=>"marsh",var other=>other??""
        };
        foreach(var stat in new[]{"spell-power","mana-per-5","spell-penetration"})
        foreach(var zone in new[]{"forest","marsh"})
            if(stats.Values.Remove($"{stat}-in-{zone}",out var value) && Match(zone,biome))
                stats.Add(stat,value);
    }

    public static void Validate(CharacterEquipmentLoadout gear)
    {
        if (gear.ConditionalStats is null || gear.ConditionalStats.Count>100 ||
            gear.Modifiers is null || gear.Modifiers.Count>50 ||
            gear.Modifiers.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Invalid equipment conditions or modifier list.");
        foreach (var rule in gear.ConditionalStats)
        {
            if (rule is null || rule.ItemId<=0 || rule.Stats is null || rule.Stats.Count==0 ||
                string.IsNullOrWhiteSpace(rule.Biome) && string.IsNullOrWhiteSpace(rule.EnemyType) &&
                string.IsNullOrWhiteSpace(rule.Modifier) ||
                rule.Stats.Any(pair=> pair.Value is < -10000 or > 10000 || pair.Key is not
                    ("spell-power" or "intellect" or "spirit" or "mana" or "mp5" or
                     "spell-critical-chance-percent" or "spell-hit-chance-percent" or
                     "fire-spell-power" or "frost-spell-power" or "shadow-damage")))
                throw new ArgumentException("Each custom item bonus needs a condition and supported stats within ±10000.");
        }
    }

    public static void Apply(CharacterEquipmentLoadout gear, CharacterEquipmentItem item)
    {
        int index=0;
        foreach (var rule in gear.ConditionalStats)
        {
            if (rule.ItemId!=item.ItemId || !Match(rule.Biome,gear.Biome) ||
                !EnemyMatches(rule.EnemyType,gear.EnemyType) ||
                !string.IsNullOrWhiteSpace(rule.Modifier) && !gear.Modifiers.Any(m=>Match(rule.Modifier,m)))
                continue;
            item.Modifiers.Add(new CharacterEquipmentModifier {
                PlacementKey=$"custom-condition-{++index}",ModifierKey=$"scenario-{rule.ItemId}-{index}",
                ModifierType="scenario",Name=$"Custom condition · {item.Name}",
                Stats=new StatCollection {Values=new(rule.Stats,StringComparer.OrdinalIgnoreCase)}
            });
        }
    }

    // Transform copies only, leaving catalog rows intact for other runs.
    public static void ResolveEnemy(StatCollection stats, string enemyType)
    {
        foreach(var stat in new[]{"spell-power","attack-power"})
        foreach(var enemy in new[]{"undead","demon","elemental","beast","humanoid","dragonkin","demons","beasts"})
            if (stats.Values.Remove($"{stat}-vs-{enemy}",out var value) && EnemyMatches(enemy.TrimEnd('s'),enemyType))
                stats.Add(stat,value);
    }
}
