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
}
