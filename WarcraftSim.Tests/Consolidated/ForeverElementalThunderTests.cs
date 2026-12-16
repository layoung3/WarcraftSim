using WarcraftSim.Api.Simulation;
using WarcraftSim.Data.Forever.Shaman;
using Xunit;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverElementalThunderTests
{
    [Fact]
    public void ThunderDiscountsLightningAfterConvectionAndPreservesMastery()
    {
        var talents = ElementalPreRaidProfileCatalog.Talents("lightning");
        var book = ForeverElementalShamanSpellbook.Create(talents, new(), 0m).ToDictionary(a => a.Key);
        Assert.DoesNotContain("lava-burst", book.Keys);
        Assert.Contains("elemental-mastery", book.Keys);
        Assert.Equal(99m, book["lightning-bolt"].ResourceCosts.Single().Amount);
        Assert.Equal(222.75m, book["chain-lightning"].ResourceCosts.Single().Amount);
        Assert.Equal(60.75m, book["lightning-bolt-rank7"].ResourceCosts.Single().Amount);
        Assert.Equal(410m * .9m * .55m, book["flame-shock"].ResourceCosts.Single().Amount);
        foreach (var key in new[] { "lightning-bolt", "lightning-bolt-rank7", "chain-lightning",
                     "lightning-overload-bolt", "lightning-overload-bolt-rank7", "lightning-overload-chain" })
            Assert.Equal(5m, book[key].Effects.Single().BonusCriticalChancePercent);
        Assert.Equal(0m, book["earth-shock"].Effects.Single().BonusCriticalChancePercent);
    }

    [Fact]
    public void TotemOfTheStormAddsBaseDamageToLightningAndItsCopiesOnly()
    {
        var talents = ElementalPreRaidProfileCatalog.Talents("lightning");
        decimal Damage(string key, bool relic) =>
            ForeverElementalShamanSpellbook.Create(talents, new(), 500m, relic)
                .Single(a => a.Key == key).Effects[0].MinimumValue;
        decimal Delta(string key) => Damage(key, true) - Damage(key, false);
        Assert.Equal(33m * 1.05m, Delta("lightning-bolt"));
        Assert.Equal(33m * 1.05m / 2m, Delta("lightning-overload-chain"));
        Assert.Equal(0m, Delta("flame-shock"));
    }

    [Fact]
    public void MaintainedCurseAffectsOnlyThePrimaryChainTarget()
    {
        var req = ElementalPreRaidProfileCatalog.Setup("throughput", "lightning");
        req.TargetCount = 3;
        req.DurationSeconds = 25;
        req.CustomPriority = ["chain-lightning", "lightning-bolt"];
        req.CaptureTimeline = true;
        decimal SecondaryDamage(bool curse)
        {
            req.MaintainCurseOfElements = curse;
            return new ElementalShamanSimRunner().Run(req).Run.Timeline
                .Where(e => e.Type == WarcraftSim.Core.Simulation.Engine.CombatEventType.Damage &&
                    e.AbilityKey == "chain-lightning" && e.TargetActorKey != "target")
                .Sum(e => e.Amount ?? 0m);
        }
        var plain = SecondaryDamage(false);
        Assert.True(plain > 0);
        Assert.Equal(plain, SecondaryDamage(true));
    }

    [Fact]
    public void RaidDamageAndSpiritAreIndependentOfTheLightningDiscount()
    {
        var req = ElementalPreRaidProfileCatalog.Setup("throughput", "lightning");
        req.DurationSeconds = 25m;
        req.CustomPriority = ["elemental-mastery", "flame-shock", "lightning-bolt"];
        req.BaseSpellHitPercent = 95m;
        req.MajorManaPotionCharges = 0;
        var runner = new ElementalShamanSimRunner();
        var baseline = runner.Run(req);
        Assert.Equal(1, baseline.ElementalMasteryCasts);
        req.MaintainCurseOfElements = true;
        var raid = runner.Run(req);
        Assert.Equal(baseline.EndingMana, raid.EndingMana);
        Assert.Equal(baseline.DamageDone * 1.1m, raid.DamageDone, 5);
        req.UseSpiritManaRegen = false;
        Assert.True(runner.Run(req).EndingMana < raid.EndingMana);
    }
}
