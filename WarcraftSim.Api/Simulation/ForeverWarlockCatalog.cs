namespace WarcraftSim.Api.Simulation;

/// <summary>Provisional caster equipment cross-checked against the Ancient of Decay and Chillhowl
/// Warlock snapshots. Keep admission item-specific, including class-exclusive cloth.</summary>
internal static class ForeverWarlockCatalog
{
    private const string Build = "7f10bcf381a8bcfce5163a0b66085293f05437fb";
    private const string Source = "https://github.com/wowsims/forever/blob/" + Build + "/";

    public static void Register(ForeverEquipmentCatalogDocument document)
    {
        HashSet<int> shared = [
            944,12545,12926,13937,13968,14112,18102,18405,18497,18534,
            11662,11766,12930,13170,13938,14136,18407,18681,18720,19426,22231,22267,
            22335,22339,22342,22403,22408,22433,270225,272393,272406,272411,272438,280057
        ];
        foreach (var item in document.Items.Where(i => i.MageSnapshot && shared.Contains(i.Id)))
        {
            item.AllowedClasses.Add("warlock");
            item.Notes.Add("Warlock use observed on Ancient of Decay or Chillhowl and checked against WoWSims Forever 7f10bcf.");
            if (item.Id is 22335 or 18534)
            {
                item.Stats["spell-power"] = 72;
                item.Notes.Add("Staff spell power from WoWSims Forever 7f10bcf scalingOptions[0].");
            }
        }

        const string deathmist = "deathmist-raiment-1681", threads = "lieutenant-commanders-threads-346";
        void Add(int id, string name, string slot, int stamina, int intellect, int power, int armor,
            string? set = null, int spirit = 0, int piercing = 0, int hit = 0)
        {
            var item = new ForeverEquipmentItem {
                Id=id, Name=name, AllowedClasses=["warlock"],
                RequiredLevel=id switch { 14153=>57, 272794 or 272801=>55, _=>60 },
                Quality=id is 14153 or 226906 or 226908 or 226909 or 226911 or 272555 ? "epic" : "rare",
                Acquisition=id switch { 14153=>"crafted", 18467=>"quest", 272555 or 272794 or 272801=>"pvp", _=>"vendor" },
                AllowedSlots=slot=="trinket1" ? ["trinket1","trinket2"] : [slot],
                ItemClass="armor", ItemSubclass=slot=="trinket1" ? "miscellaneous" : "cloth",
                UniqueEquipped=id==18467, SetKey=set, MageSnapshot=true, VerificationStatus="client",
                SourceUrl=Source+"assets/database/db.json", SourceBuild=Build, DataConfidence="provisional",
                SourceStatus="published-warlock-client", ImplementationStatus="static",
                Stats=new() { ["spell-power"]=power }
            };
            if (armor>0) item.Stats["armor"]=armor;
            if (stamina>0) item.Stats["stamina"]=stamina;
            if (intellect>0) item.Stats["intellect"]=intellect;
            if (spirit>0) item.Stats["spirit"]=spirit;
            if (piercing>0) item.Stats["spell-penetration"]=piercing;
            if (hit>0) item.Stats["hit-rating"]=hit;
            if (id==14153) item.Notes.Add("Pet heal on use omitted.");
            if (id==18467) item.Stats["nature-resistance"]=15;
            document.Items.Add(item);
        }
        Add(14153,"Robe of the Void","chest",10,9,46,96);
        Add(18467,"Royal Seal of Eldre'Thalas","trinket1",0,0,18,0);
        Add(226905,"Deathmist Belt","waist",13,13,12,52,deathmist,8,2);
        Add(226906,"Deathmist Robe","chest",23,22,11,93,deathmist,14,4);
        Add(226907,"Deathmist Bracers","wrist",12,12,7,40,deathmist,piercing:1);
        Add(226908,"Deathmist Sandals","feet",22,14,12,64,deathmist,10);
        Add(226909,"Deathmist Mask","head",24,24,18,75,deathmist,hit:10);
        Add(226910,"Deathmist Leggings","legs",21,18,15,81,deathmist,hit:10);
        Add(226911,"Deathmist Wraps","hands",16,13,13,54,deathmist,hit:10);
        Add(226912,"Deathmist Mantle","shoulder",13,16,12,69,deathmist,piercing:2);
        Add(272555,"Premier Legionnaire's Felweave Bracers","wrist",21,10,12,46);
        Add(272794,"Premier Dreadweave Boots","feet",19,7,14,59,threads);
        Add(272801,"Premier Dreadweave Mantle","shoulder",19,12,9,64,threads);

        void Bonus(string key, int pieces, Dictionary<string,decimal> stats, string note) =>
            document.Sets.Add(new ForeverEquipmentSetBonus {
                Key=key, RequiredPieces=pieces, Stats=stats, Notes=note, SourceBuild=Build,
                Name=key==threads ? "Lieutenant Commander's Threads" : "Deathmist Raiment",
                SourceUrl=Source+(key==threads ? "sim/warlock/item_sets.go" : "sim/common/forever/items_sets.go"),
                DataConfidence="provisional", ImplementationStatus="modeled"
            });
        Bonus(threads,2,new(){["spell-power"]=23},"+23 spell power");
        Bonus(deathmist,2,new(){["arcane-resistance"]=8,["fire-resistance"]=8,["frost-resistance"]=8,
            ["nature-resistance"]=8,["shadow-resistance"]=8},"+8 all resistances");
        Bonus(deathmist,3,new(){["mp5"]=8},"8 mana per 5 seconds");
        Bonus(deathmist,6,new(){["spell-power"]=23},"+23 spell power. Defensive heal and fear omitted.");
    }
}
