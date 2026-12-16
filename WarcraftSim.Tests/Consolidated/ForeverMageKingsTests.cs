using WarcraftSim.Api.Simulation;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageKingsTests
{
    [Theory]
    [InlineData(false, 459, 7818)]
    [InlineData(true, 484, 8193)]
    public void KingsMatchesLoggedIntellectAndManaWithAndWithoutStaff(bool staff, int intellect, int mana)
    {
        var r = MageSimRequest.CreatePreset("arcane");
        r.Character.BaseStats.Set("intellect", 326m);
        r.Talents.Ranks["arcane-mind"] = 5;
        r.ExternalModifiers.Buffs = ["arcane-intellect", "mark-of-the-wild", "greater-blessing-of-kings"];
        if (staff) r.ExternalModifiers.Buffs.Add("headmasters-charge");
        r.ExternalModifiers.Consumables = ["kreegs-stout-beatdown", "scroll-of-cat-familiar"];
        r.DurationSeconds = 10m;
        r.CustomPriority = ["arcane-blast"];
        r.BaseSpellHitPercent = 100m;
        var result = new MageSimRunner().Run(r);
        Assert.Equal(mana, result.MaximumMana);
        Assert.Equal(intellect * .12m, result.Run.CustomMetrics["mage-arcane-base-bonus-per-stack"]);
        Assert.Equal(intellect * .48m, result.Run.CustomMetrics["mage-arcane-peak-bonus-spell-power"]);
    }

    [Fact]
    public void ExternalKingsCannotDoubleUpWithPaladinClassBlessing()
    {
        Assert.Throws<ArgumentException>(() => ForeverExternalModifierCatalog.ApplyToProfile(
            new() { Level = 60, ClassKey = "paladin" }, new() { Buffs = ["greater-blessing-of-kings"] }));
    }
}
