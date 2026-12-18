using WarcraftSim.Core.Abilities;
using WarcraftSim.Data.Forever.Rogue;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverRogueRaidSpellbookTests
{
    private static Dictionary<string, AbilityDefinition> Book(string spec, bool dagger = true, bool raid = true) =>
        ForeverRogueSpellbook.Create(spec, ForeverRogueClassTalents.Starter(spec),
            new ForeverRogueTuning { MainHandSpeedSeconds = 1.5m, MainHandWeaponDamage = 5m },
            attackPower: 1000m, bothDaggers: dagger, behindTarget: true, mainHandIsDagger: dagger,
            useClassWideTalents: true, raid: raid).ToDictionary(a => a.Key);

    [Fact]
    public void BothMutilateStrikesShareAvoidanceButRollIndependentCriticals()
    {
        var strikes = Book("assassination")["mutilate"].Effects;
        Assert.True(strikes[0].CanMiss);
        Assert.False(strikes[1].CanMiss);
        Assert.Equal(strikes[0].Key, strikes[1].DependsOnEffectKey);
        Assert.Equal(EffectDependencyConditions.Landed, strikes[1].DependencyCondition);
        Assert.All(strikes, strike => Assert.True(strike.CanCrit));
    }

    [Fact]
    public void RuptureUsesAllPointsForBaseDamageAndOnlyThreeForAttackPower()
    {
        Assert.Equal(58.33m, ForeverRogueSpellbook.RuptureTick(1000m, 1));
        Assert.Equal(92.99m, ForeverRogueSpellbook.RuptureTick(1000m, 3));
        Assert.Equal(104.15m, ForeverRogueSpellbook.RuptureTick(1000m, 5));
    }

    [Fact]
    public void GhostlyStrikeNormalizesBothWeaponTypesAndGarroteScalesWithOpportunity()
    {
        var subtlety = Book("subtlety");
        var dagger = subtlety["ghostly-strike"].Effects[0];
        var sword = Book("subtlety", dagger: false)["ghostly-strike"].Effects[0];
        Assert.Equal(1.8m * 1.7m / 14m, dagger.ScalingCoefficient);
        Assert.Equal(1.25m * 2.4m / 14m, sword.ScalingCoefficient);
        var garrote = subtlety["garrote"];
        Assert.Equal(30m, garrote.ResourceCosts.Single().Amount);
        var tick = garrote.Effects.Single();
        Assert.Equal("attack-power", tick.ScalingStatKey);
        Assert.Equal(130.8m, tick.MinimumValue);
        Assert.Equal(.0413802m, tick.ScalingCoefficient);
    }

    [Fact]
    public void RaidCooldownsRespectGlobalRecoveryAndPremeditationWorksOutsideStealth()
    {
        var subtlety = Book("subtlety");
        Assert.Empty(subtlety["premeditation"].RequiredSourceAuraKeys);
        Assert.True(subtlety["premeditation"].IsOffGlobalCooldown);
        Assert.False(subtlety["preparation"].IsOffGlobalCooldown);
        Assert.False(Book("combat")["adrenaline-rush"].IsOffGlobalCooldown);
        var original = Book("subtlety", raid: false);
        Assert.Contains("rogue-stealth", original["premeditation"].RequiredSourceAuraKeys);
        Assert.True(original["preparation"].IsOffGlobalCooldown);
    }
}
