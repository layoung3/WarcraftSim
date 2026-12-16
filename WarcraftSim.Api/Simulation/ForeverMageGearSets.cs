using System.Text.Json;

namespace WarcraftSim.Api.Simulation;

/// <summary>Thresholds from Forever tooltips. Distinct sets can share display names.</summary>
public static class ForeverMageGearSets
{
    public static void Register(ForeverEquipmentCatalogDocument document)
    {
        var assembly=typeof(ForeverMageGearSets).Assembly;
        using var stream=assembly.GetManifestResourceStream(assembly.GetManifestResourceNames()
            .Single(x=>x.EndsWith("forever-mage-set-stats.json",StringComparison.Ordinal)))!;
        var bonuses=JsonSerializer.Deserialize<List<ForeverEquipmentSetBonus>>(stream,JsonSerializerOptions.Web)!;
        document.Sets.AddRange(bonuses.Where(b=>document.Items.Any(i=>i.SetKey==b.Key)));
        // Community drop tables supply two conditional pieces missing from the client snapshot.
        const string source="https://xnwlk.github.io/WarlockSIM/data/item-db.js";
        void RaidDrop(int id,string name,List<string> slots,Dictionary<string,decimal> stats)
        {
            if (document.Items.Any(i=>i.Id==id)) return;
            document.Items.Add(new ForeverEquipmentItem {
                Id=id,Name=name,AllowedSlots=slots,AllowedClasses=["mage"],Stats=stats,
                RequiredLevel=60,Quality="epic",ItemClass="armor",ItemSubclass=id==278976?"cloth":"miscellaneous",
                MageSnapshot=true,Acquisition="raid",SourceStatus="community-provisional",SourceUrl=source,
                DataConfidence="provisional",ImplementationStatus="static",VerificationStatus="community",
                Notes=["Conditional stats from https://xnwlk.github.io/WarlockSIM/data/trinkets.js"]
            });
        }
        RaidDrop(278976,"Footpads of Final Judgment",["feet"],new(){
            ["spell-power"]=21,["intellect"]=19,["stamina"]=8,["spell-power-vs-humanoid"]=30});
        RaidDrop(278419,"Old Gloomlurker Eye",["trinket1","trinket2"],new(){["spell-power-vs-elemental"]=35});
        ForeverGearConditions.SplitBiomeStats(document);
        document.Sets.RemoveAll(s=>s.Key=="frostfire-regalia" && s.RequiredPieces==2);
        void Add(string key, string name, int source, int count, string note,
            Dictionary<string, decimal>? stats = null)
        {
            if (!document.Items.Any(i => i.SetKey == key)) return;
            document.Sets.Add(new ForeverEquipmentSetBonus {
                Key = key, Name = name, RequiredPieces = count, Stats = stats ?? [],
                Modeled = stats != null, Notes = note,
                SourceUrl = $"https://bindonforever.com/item/{source}",
                SourceBuild = "1.60.1.71346", DataConfidence = "published-client-tooltip",
                ImplementationStatus = stats == null ? "not-modeled" : "modeled"
            });
        }
        Dictionary<string,decimal> Resist() => new() {
            ["arcane-resistance"]=8, ["fire-resistance"]=8, ["frost-resistance"]=8,
            ["nature-resistance"]=8, ["shadow-resistance"]=8
        };
        const string freeze="When struck, 2% chance to freeze the attacker for 3 seconds (60s cooldown). Defensive effect outside solo DPS.";
        const string energize="5% chance per completed spellcast to restore 200 mana.";
        const string live="sorcerers-regalia-forever", legacy="sorcerers-regalia", magister="magisters-regalia";
        const string title="Sorcerer's Regalia", old="Sorcerer's Regalia (517)", basic="Magister's Regalia";
        Add(live,title,226929,2,"+8 all resistances",Resist());
        Add(live,title,226929,3,"8 mana per 5 seconds",new(){["mp5"]=8});
        Add(live,title,226929,4,energize,new(){["mage-set-energize"]=1});
        Add(live,title,226929,5,freeze);
        Add(live,title,226929,6,"+23 spell power",new(){["spell-power"]=23});
        Add(legacy,old,22065,2,"+8 all resistances",Resist());
        Add(legacy,old,22065,4,freeze);
        Add(legacy,old,22065,6,"+23 spell power",new(){["spell-power"]=23});
        Add(legacy,old,22065,8,"+200 armor",new(){["armor"]=200});
        Add(magister,basic,16686,2,"+8 all resistances",Resist());
        Add(magister,basic,16686,3,"+18 spell power",new(){["spell-power"]=18});
        Add(magister,basic,16686,4,freeze);
        Add(magister,basic,16686,5,energize,new(){["mage-set-energize"]=1});
        Add(magister,basic,16686,6,"8 mana per 5 seconds",new(){["mp5"]=8});
        const string mana="forever-set-2098", mf="Manaflare Regalia";
        Add(mana,mf,273907,2,"+1% spell hit",new(){["spell-hit-chance-percent"]=1});
        Add(mana,mf,273907,3,"Counterspell cooldown reduced by 5s.");
        Add(mana,mf,273907,4,"+21 spell power vs elementals",new(){["spell-power-vs-elemental"]=21});
        Add(mana,mf,273907,5,"Arcane Power cooldown -60s, Combustion lasts 4 crits, Fingers of Frost chance +5%.",new(){["mage-manaflare"]=1});
        if (document.Items.Any(i=>i.SetKey=="forever-set-241"))
            document.Sets.Add(new ForeverEquipmentSetBonus {
                Key="forever-set-241",Name="Scale of the Gods",RequiredPieces=2,
                Notes="+53 spell power vs dragonkin, +10 all resistances",SourceUrl=source,
                DataConfidence="community-provisional",ImplementationStatus="modeled",
                Stats=new(){["spell-power-vs-dragonkin"]=53,["arcane-resistance"]=10,["fire-resistance"]=10,
                    ["frost-resistance"]=10,["nature-resistance"]=10,["shadow-resistance"]=10}
            });
        Add("frostfire-regalia","Frostfire Regalia",22498,2,"Evocation cooldown -60s",new(){["mage-evocation-reduction"]=60});
        if(document.Items.Any(i=>i.SetKey=="arcanist-regalia"))
            document.Sets.Add(new ForeverEquipmentSetBonus {
                Key="arcanist-regalia",Name="Arcanist Regalia",RequiredPieces=3,
                Notes="+18 spell power",Stats=new(){["spell-power"]=18},
                SourceUrl="https://foreverchanges.pro/sets/201/arcanist-regalia",
                SourceBuild="1.60.1.71427",DataConfidence="published-client-tooltip",ImplementationStatus="modeled"
            });
    }
}
