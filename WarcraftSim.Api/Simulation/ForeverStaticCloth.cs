namespace WarcraftSim.Api.Simulation;

// Exact historical rows with positive class masks, no effects, sets, skill or
// faction requirements. Bit 32 is reserved and grants no playable class.
internal static class ForeverStaticCloth
{
    internal const string Kind="historical-forever-gear-catalog";
    private const string Build="1.60.1.69893";
    private const string Url="https://github.com/gunba/wow-forever-sim/blob/1cc5ae1e9abdbf941b7326d2d90421822dce31ba/assets/db_inputs/forever_gear_catalog.json";
    private const string Hash="b3135bf7615da5ed5cdc92b3e0a8a812f65691ebb364c2ea819fb9d9ec65815e";

    internal static List<ForeverEquipmentItem> Items() => [
        Cloth(18263,"Flarecore Wraps","wrist",60,"epic",new(){
            ["armor"]=43,["intellect"]=8,["fire-resistance"]=7,["mp5"]=9}),
        Cloth(18405,"Belt of the Archmage","waist",57,"epic",new(){
            ["armor"]=54,["intellect"]=16,["stamina"]=10,["spell-power"]=20,["critical-strike-rating"]=14}),
        Cloth(20539,"Runed Stygian Belt","waist",58,"rare",new(){
            ["armor"]=50,["stamina"]=10,["shadow-resistance"]=20,["shadow-power"]=11})
    ];

    private static ForeverEquipmentItem Cloth(int id,string name,string slot,int level,string quality,
        Dictionary<string,decimal> stats)
    {
        string[] classes=["warrior","paladin","hunter","rogue","priest","shaman","mage","warlock","druid"];
        return new() {
            Id=id,Name=name,AllowedSlots=[slot],AllowedClasses=[..classes],RequiredLevel=level,
            ItemClass="armor",ItemSubclass="cloth",Quality=quality,BindType="bind-on-equip",Stats=stats,
            SourceBuild=Build,SourceUrl=Url,SourceStatus="historical-forever-client-catalog",
            VerificationStatus="historical-client-record",DataConfidence="provisional",ImplementationStatus="fully-implemented",
            ClassRestrictionEvidence=new(){
                ItemId=id,SourceKind=Kind,RawMask=1535,Status="restricted",DataConfidence="provisional",
                SourceAllowedClasses=[..classes],SourceBuild=Build,SourceUrl=Url,SourceSha256=Hash
            }
        };
    }

    internal static bool Matches(ForeverEquipmentItem item,ForeverEquipmentClassRestrictionEvidence evidence)
    {
        var expected=Items().SingleOrDefault(i=>i.Id==item.Id);
        return expected is not null && evidence.ItemId==item.Id && evidence.RawMask==1535 &&
            evidence.SourceBuild==Build && evidence.SourceUrl==Url && evidence.SourceSha256==Hash &&
            evidence.Status=="restricted" && evidence.DataConfidence=="provisional" &&
            evidence.SourceAllowedClasses?.SequenceEqual(expected.AllowedClasses)==true &&
            item.AllowedClasses?.SequenceEqual(expected.AllowedClasses)==true &&
            item.AllowedSlots?.SequenceEqual(expected.AllowedSlots)==true &&
            item.AllowedFactions is {Count:0} && item.Name==expected.Name &&
            item.ItemClass=="armor" && item.ItemSubclass=="cloth" && item.RequiredLevel==expected.RequiredLevel &&
            item.SourceBuild==Build && item.SourceUrl==Url && item.SourceStatus==expected.SourceStatus &&
            item.VerificationStatus==expected.VerificationStatus && item.DataConfidence=="provisional" &&
            item.SetKey is null && item.Weapon is null && item.Effects is {Count:0} &&
            item.Stats?.Count==expected.Stats.Count &&
            expected.Stats.All(pair=>item.Stats.TryGetValue(pair.Key,out var value) && value==pair.Value);
    }
}
