using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Druid;

namespace WarcraftSim.Tests.Consolidated;

public sealed class BalanceRaidSupportTests
{
    [Fact]
    public void MaintainedCurseScalesDirectAndPeriodicMagicWithoutChangingCosts()
    {
        var request = new BalanceDruidSimRequest
        {
            Talents = BalanceTalentTree71427.CreatePreset(),
            DurationSeconds = 45m, BaseSpellHitPercent = 100m,
            CustomPriority = ["insect-swarm", "starfire", "wrath"]
        };
        var runner = new BalanceDruidSimRunner();
        var solo = runner.Run(request);
        request.MaintainCurseOfElements = true;
        var raid = runner.Run(request);
        Assert.Equal(solo.EndingMana, raid.EndingMana);
        foreach (var key in new[] { "starfire", "insect-swarm" })
        {
            Assert.True(solo.DamageByAbility[key] > 0m);
            Assert.Equal(solo.DamageByAbility[key] * 1.10m, raid.DamageByAbility[key], 3);
        }
    }

    [Fact]
    public void SpiritBasedInnervateMatchesManualRateWithoutOverwritingTuning()
    {
        var request = new BalanceDruidSimRequest
        {
            UseSpiritBasedManaRegen = true, InnervateAtSeconds = 0m,
            StartingManaPercent = 30m, MajorManaPotionCharges = 0,
            DurationSeconds = 12m, CustomPriority = ["innervate", "wrath"]
        };
        request.Character.BaseStats.Set("spirit", 228m);
        request.Tuning.ManaRegenPerSecond = 1m;
        var runner = new BalanceDruidSimRunner();
        var automatic = runner.Run(request);
        Assert.Equal(1m, request.Tuning.ManaRegenPerSecond);
        request.UseSpiritBasedManaRegen = false;
        Assert.True(automatic.EndingMana > runner.Run(request).EndingMana);
        request.Tuning.ManaRegenPerSecond = 34.75m;
        Assert.Equal(automatic.EndingMana, runner.Run(request).EndingMana);
    }

    [Fact]
    public void TimedInnervateWaitsForNextDecisionEvenWhenAlreadyLow()
    {
        var request = new BalanceDruidSimRequest
        {
            StartingManaPercent = 32m, DurationSeconds = 28m,
            CustomPriority = ["innervate", "wrath"], InnervateAtSeconds = 5m,
            MajorManaPotionCharges = 0, UseOmenOfClarity = false
        };
        var runner = new BalanceDruidSimRunner();
        var result = runner.Run(request);
        var cast = Assert.Single(result.Run.Timeline, e =>
            e.Type == CombatEventType.AbilityCastCompleted && e.AbilityKey == "innervate");
        Assert.InRange(cast.TimeSeconds, 5m, 7m);
        request.InnervateAtSeconds = request.DurationSeconds;
        Assert.Throws<ArgumentException>(() => runner.Run(request));
    }

    [Theory]
    [InlineData("starfire", "starfire-impact", true)]
    [InlineData("wrath", "wrath-impact", true)]
    [InlineData("insect-swarm", "insect-swarm-tick", true)]
    [InlineData("moonfire", "moonfire-impact", true)]
    [InlineData("moonfire", "moonfire-tick", false)]
    [InlineData("hurricane", "hurricane-tick", false)]
    public void PiercingRespectsDeliveryAndPreservesCriticalHits(string spell, string effect, bool eligible)
    {
        var request = new BalanceDruidSimRequest
        {
            Talents = BalanceTalentTree71427.CreatePreset(), DurationSeconds = 11m,
            CustomPriority = [spell], BaseSpellHitPercent = 100m, SpellCritPercent = 100m,
            UseOmenOfClarity = false
        };
        var runner = new BalanceDruidSimRunner();
        CombatEvent First() => runner.Run(request).Run.Timeline.First(e =>
            e.Type == CombatEventType.Damage && e.EffectKey == effect);
        var baseline = First();
        request.Character.BaseStats.Set("spell-penetration", 499m);
        var hit = First();
        Assert.True(hit.IsCritical);
        // 499 piercing at level 60 centers the distribution on 50%.
        if (eligible) Assert.Contains(hit.Amount!.Value / baseline.Amount!.Value, new[] {1.4m, 1.5m, 1.6m});
        else Assert.Equal(baseline.Amount, hit.Amount);
    }

    [Fact]
    public void ArcaneGlovesOnlyRaiseStarfireAndMoonfire()
    {
        var request = new BalanceDruidSimRequest
        {
            Talents = BalanceTalentTree71427.CreatePreset(), DurationSeconds = 25m,
            BaseSpellHitPercent = 100m, UseOmenOfClarity = false
        };
        var runner = new BalanceDruidSimRunner();
        var normal = runner.Run(request).DamageByAbility;
        request.Character.BaseStats.Set("arcane-power", 20m);
        var enchanted = runner.Run(request).DamageByAbility;
        Assert.True(enchanted["starfire"] > normal["starfire"]);
        Assert.True(enchanted["moonfire"] > normal["moonfire"]);
        Assert.Equal(normal["wrath"], enchanted["wrath"]);
        Assert.Equal(normal["insect-swarm"], enchanted["insect-swarm"]);
    }
}
