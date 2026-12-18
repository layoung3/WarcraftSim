using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Characters.Equipment;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverWarlockEquipmentTests
{
    private static CharacterEquipmentLoadout Loadout(params int[] ids) => new() {
        Items=ids.Select(id=>new CharacterEquipmentItem {
            SlotKey=ForeverEquipmentCatalog.FindItem(id).AllowedSlots[0], ItemId=id
        }).ToList()
    };

    [Theory]
    [InlineData(944, "fire-spell-power", 100)]
    [InlineData(12545, "spell-power", 18)]
    [InlineData(12926, "fire-spell-power", 24)]
    [InlineData(13937, "spell-power", 90)]
    [InlineData(13968, "spell-critical-chance-percent", 1)]
    [InlineData(14112, "shadow-damage", 26)]
    [InlineData(18102, "spell-power", 18)]
    [InlineData(18405, "spell-power", 20)]
    [InlineData(18497, "spell-power", 12)]
    [InlineData(18534, "spell-power", 72)]
    public void ChillhowlGearResolvesForWarlocks(int id, string stat, int expected)
    {
        Assert.Equal(expected, ForeverSharedEquipmentResolver.Resolve(Loadout(id), "warlock").RawStats.Get(stat));
    }

    [Fact]
    public void ShadowWrathSuffixRequiresMatchingItemAndModifier()
    {
        var gear=Loadout(11766);
        // WoWSims Forever 7f10bcf suffix allocation 10296, item 11766 has 18 property points.
        gear.ConditionalStats.Add(new() {
            ItemId=11766, Modifier="suffix-12980", Stats=new() { ["shadow-damage"]=Math.Round(10296m*18/10000) }
        });
        decimal ShadowPower() => ForeverSharedEquipmentResolver.Resolve(gear,"warlock").RawStats.Get("shadow-damage");
        Assert.Equal(0,ShadowPower());
        gear.Modifiers.Add("suffix-12980");
        Assert.Equal(19,ShadowPower());
        gear.Items.Clear();
        Assert.Equal(0,ShadowPower());
    }

    [Fact]
    public void SharedStaffSupportsBothCastersAndKeepsItsTwoHandEnchant()
    {
        var gear=Loadout(22335);
        gear.Items.Single().EnchantSpellId=1219580;
        gear.Items.Single().TemporaryEnchantSpellId=25121;
        foreach (var caster in new[] { "mage", "warlock" })
        {
            Assert.True(ForeverEquipmentEligibility.Assess(ForeverEquipmentCatalog.FindItem(22335),caster).CanExecute);
            Assert.Equal(72+65+24,ForeverSharedEquipmentResolver.Resolve(gear,caster).RawStats.Get("spell-power"));
        }
    }

    [Fact]
    public void WarlockClassSetsStayRestrictedAndGrantEachBonusOnlyAtThreshold()
    {
        var gear=Loadout(226905,226907,226910,226911,226912,226909);
        Assert.False(ForeverEquipmentEligibility.Assess(ForeverEquipmentCatalog.FindItem(226905),"mage").CanExecute);
        Assert.Throws<ArgumentException>(()=>ForeverSharedEquipmentResolver.Resolve(gear,"mage"));
        var six=ForeverSharedEquipmentResolver.Resolve(gear,"warlock").RawStats;
        Assert.Equal(8,six.Get("mp5"));
        Assert.Equal(12+7+15+13+12+18+23,six.Get("spell-power"));
        gear.Items.RemoveAt(5);
        var five=ForeverSharedEquipmentResolver.Resolve(gear,"warlock").RawStats;
        Assert.Equal(8,five.Get("mp5"));
        Assert.Equal(12+7+15+13+12,five.Get("spell-power"));
        Assert.Equal(14+9+23,ForeverSharedEquipmentResolver.Resolve(Loadout(272794,272801),"warlock").RawStats.Get("spell-power"));
    }
}
