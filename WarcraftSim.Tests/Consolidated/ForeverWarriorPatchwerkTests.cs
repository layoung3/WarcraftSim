using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverWarriorPatchwerkTests
{
    [Fact]
    public void DualWieldOpensOffHandHalfASwingAfterMainHand()
    {
        var request = new WarriorSimRequest
        {
            Preset = "fury", DualWield = true, IsTwoHanded = false,
            OffHandSpeedSeconds = 2.3m, OpeningAutoAttackSeconds = .1m,
            DurationSeconds = 5m, Iterations = 1, CaptureRepresentativeTimeline = true,
            UseBloodrage = false, UseHeroicStrike = false
        };
        var events = new ForeverWarriorSimRunner().Run(request).Batch.RepresentativeRun.Timeline;
        Assert.Equal(.1m, events.First(e => e.Type == CombatEventType.Damage && e.AbilityKey == "main-hand-auto").TimeSeconds);
        Assert.Equal(new[] { 1.25m, 3.55m }, events.Where(e => e.Type == CombatEventType.Damage &&
            e.AbilityKey == "off-hand-auto").Select(e => e.TimeSeconds));
    }

    [Theory]
    [InlineData("arms")]
    [InlineData("fury")]
    [InlineData("protection")]
    public void AutomaticBloodrageRequiresMoreThanTheHealthCost(string preset)
    {
        var request = new WarriorSimRequest
        {
            ShieldEquipped = preset == "protection", IsTwoHanded = preset != "protection",
            TankMode = preset == "protection", EnableBossAutoAttacks = preset == "protection",
            BossFirstSwingSeconds = .9m, BossSwingMinimumDamage = 0m, BossSwingMaximumDamage = 0m,
            Preset = preset, MaximumHealth = 337.8m, DurationSeconds = 1m, Iterations = 1,
            CaptureRepresentativeTimeline = true, UseBloodrage = true, ImmediateOpeningSwing = false
        };
        var runner = new ForeverWarriorSimRunner();
        var blocked = runner.Run(request).Batch.RepresentativeRun;
        Assert.False(blocked.Summary.PrimaryActorDied);
        Assert.DoesNotContain(blocked.Timeline, e => e.AbilityKey == "bloodrage");
        request.MaximumHealth += 1m;
        var allowed = runner.Run(request).Batch.RepresentativeRun;
        Assert.Contains(allowed.Timeline, e => e.AbilityKey == "bloodrage" && e.Amount == -337.8m);
        Assert.False(allowed.Summary.PrimaryActorDied);
    }

    [Theory]
    [InlineData(3059)]
    [InlineData(5000)]
    public void BloodrageChargesBaseHealthIndependentOfGear(int maximumHealth)
    {
        var request = new WarriorSimRequest
        {
            Preset = "fury", MaximumHealth = maximumHealth, DurationSeconds = 5m,
            Iterations = 1, CaptureRepresentativeTimeline = true, UseBloodrage = true
        };
        var events = new ForeverWarriorSimRunner().Run(request).Batch.RepresentativeRun.Timeline;
        var cost = Assert.Single(events, e => e.AbilityKey == "bloodrage" && e.Type == CombatEventType.HealthChanged);
        Assert.Equal(-337.8m, cost.Amount);
    }

    [Theory]
    [InlineData("arms", "mortal-strike", 24)]
    [InlineData("fury", "bloodthirst", 24)]
    [InlineData("fury", "whirlwind", 0)]
    public void AvoidedSignatureStrikesRefundEightyPercentButWhirlwindDoesNot(
        string preset, string ability, int refund)
    {
        var request = new WarriorSimRequest
        {
            Preset = preset, StartingStance = "berserker", StartingRage = 30m,
            DurationSeconds = 1m, Iterations = 1, TargetDodgePercent = 100m,
            UseBloodrage = false, ImmediateOpeningSwing = false,
            MeleeHitPercent = 100m, CaptureRepresentativeTimeline = true,
            RotationMode = "custom", CustomRotation = [new() { Action = ability }]
        };
        var events = new ForeverWarriorSimRunner().Run(request).Batch.RepresentativeRun.Timeline;
        Assert.Contains(events, e => e.Type == CombatEventType.Damage && e.AbilityKey == ability && e.ResultKey == "dodge");
        var payments = events.Where(e => e.ResourceKey == "rage").ToList();
        Assert.Equal(ability == "whirlwind" ? -25m : -30m, payments.First().Amount);
        Assert.Equal(refund, payments.Where(e => e.Amount > 0).Sum(e => e.Amount));
        Assert.Equal(ability == "whirlwind" ? 5m : 24m, payments.Last().ResourceTotalAfter);
    }
}
