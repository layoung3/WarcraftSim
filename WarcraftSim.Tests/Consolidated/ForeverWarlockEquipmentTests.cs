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
