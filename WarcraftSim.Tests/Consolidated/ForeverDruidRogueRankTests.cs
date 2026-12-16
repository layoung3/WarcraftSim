using WarcraftSim.Data.Forever.Druid;
using WarcraftSim.Data.Forever.Rogue;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverDruidRogueRankTests
{
    [Theory]
    [InlineData(1, 1.9, 3.4, 108)]
    [InlineData(5, 1.5, 3.0, 60)]
    public void StarlightWrathBenefitsBothCastsButOnlyWrathMana(int rank, double wrathTime,
        double starfireTime, int mana)
    {
        var talents = new ForeverBalanceDruidTalents { Ranks = new() { ["starlight-wrath"] = rank } };
        talents.Validate();
        var book = ForeverBalanceDruidSpellbook.Create(talents, new(), 0m).ToDictionary(a => a.Key);
        Assert.Equal((decimal)wrathTime, book["wrath"].CastTimeSeconds);
        Assert.Equal((decimal)starfireTime, book["starfire"].CastTimeSeconds);
        Assert.Equal((decimal)mana, book["wrath"].ResourceCosts.Single().Amount);
        Assert.Equal(340m, book["starfire"].ResourceCosts.Single().Amount);
    }

    [Theory]
    [InlineData("improved-wrath")]
    [InlineData("improved-starfire")]
    public void HistoricalTimingRanksCannotStackWithStarlightWrath(string legacy)
    {
        var talents = new ForeverBalanceDruidTalents { Ranks = new() { [legacy] = 5 } };
        talents.Validate();
        talents.Ranks["starlight-wrath"] = 1;
        Assert.Throws<ArgumentException>(() => talents.Validate());
        Assert.Equal(5, talents.Rank(legacy));
    }

    [Fact]
    public void ClassWideDaggerStrikesNormalizePowerAndMultiplyFlatDamageOnce()
    {
        var tuning = new ForeverRogueTuning { MainHandWeaponDamage = 100m, MainHandSpeedSeconds = 2.6m };
        var current = ForeverRogueSpellbook.Create("assassination", new(), tuning, 140m,
            true, true, true, true).ToDictionary(a => a.Key);
        var backstab = current["backstab"].Effects.Single();
        var ambush = current["ambush"].Effects.Single();
        Assert.Equal(360m, backstab.MinimumValue);
        Assert.Equal(540m, ambush.MinimumValue);
        Assert.Equal(1.5m * 1.7m / 14m, backstab.ScalingCoefficient);
        Assert.Equal(2.5m * 1.7m / 14m, ambush.ScalingCoefficient);
        Assert.Equal(109m, current["garrote"].Effects.Single().MinimumValue);

        tuning.ClassWideBackstabBaseDamage = 150m;
        tuning.ClassWideGarroteTickDamage = 0m;
        var book = ForeverRogueSpellbook.Create("assassination", new(), tuning, 0m,
            true, true, true, true).ToDictionary(a => a.Key);
        Assert.Equal(375m, book["backstab"].Effects.Single().MinimumValue);
        Assert.Equal(0m, book["garrote"].Effects.Single().MinimumValue);

        var legacy = ForeverRogueSpellbook.Create("assassination", new(), tuning, 0m, true)
            .ToDictionary(a => a.Key);
        Assert.Equal(235m, legacy["backstab"].Effects.Single().MinimumValue);
        Assert.Equal(400m, legacy["ambush"].Effects.Single().MinimumValue);
        Assert.Equal(65m, legacy["garrote"].Effects.Single().MinimumValue);
    }
}
