using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Characters.Equipment;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMagePassiveItemTests
{
    private static CharacterEquipmentLoadout Gear(int id) => new()
    {
        Items = [new() { ItemId = id, SlotKey = ForeverEquipmentCatalog.FindItem(id).AllowedSlots.Single() }]
    };

    [Theory]
    [InlineData(276632, "spell-power", 74)]
    [InlineData(276631, "spell-power", 32)]
    [InlineData(2163, "spell-hit-chance-percent", 1)]
    [InlineData(278224, "spell-hit-chance-percent", 1.1)]
    [InlineData(278461, "spell-hit-chance-percent", 1.3)]
    [InlineData(18483, "mp5", 2)]
    [InlineData(274425, "spell-power", 6)]
    [InlineData(1155, "spell-power", 32)]
    [InlineData(2042, "spell-power", 16)]
    [InlineData(2280, "spell-power", 32)]
    [InlineData(9452, "spell-power", 36)]
    [InlineData(228166, "spell-power", 98)]
    [InlineData(251534, "spell-power", 26)]
    [InlineData(275647, "spell-power", 32)]
    [InlineData(287025, "spell-power", 62)]
    public void PassiveWeaponContributesStatsWithoutCastingProcs(int id, string key, double expected)
    {
        var item = ForeverEquipmentCatalog.FindItem(id);
        Assert.True(ForeverEquipmentEligibility.Assess(item, "mage").CanExecute);
        Assert.Equal("inactive-in-mage-dps", Assert.Single(item.Effects).Kind);
        var resolved = ForeverSharedEquipmentResolver.Resolve(Gear(id), "mage");
        Assert.Equal((decimal)expected, resolved.RawStats.Get(key));
        Assert.Empty(ForeverEquipmentEffectsCatalog.Select(resolved.Loadout));
    }

    [Fact]
    public void MageAtieshAppliesSeparateHitAndAuraCritOnce()
    {
        var gear = Gear(22589);
        for (var i = 0; i < 2; i++)
        {
            var stats = ForeverSharedEquipmentResolver.Resolve(gear, "mage").RawStats;
            Assert.Equal(2m, stats.Get("spell-critical-chance-percent"));
            Assert.Equal(2m, stats.Get("spell-hit-chance-percent"));
            Assert.Equal(150m, stats.Get("spell-power"));
            Assert.Equal(32m, stats.Get("intellect"));
        }
        Assert.Throws<ArgumentException>(() => ForeverSharedEquipmentResolver.Resolve(gear, "warlock"));
        foreach (var other in new[] { 22630, 22631, 22632 })
            Assert.Throws<ArgumentException>(() => ForeverSharedEquipmentResolver.Resolve(Gear(other), "mage"));
    }
}
