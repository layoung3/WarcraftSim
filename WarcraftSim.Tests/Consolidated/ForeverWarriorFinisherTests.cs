using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverWarriorFinisherTests
{
    private static WarriorSimRequest Strike(string action) => new()
    {
        Preset = "fury", StartingStance = "berserker", StartingRage = 100m,
        DurationSeconds = 1m, ExecutePhaseDurationSeconds = 1m, Iterations = 1,
        UseExecute = true, UseHeroicStrike = true, UseBloodrage = false,
        ImmediateOpeningSwing = action != "execute", OpeningAutoAttackSeconds = .1m,
        MeleeHitPercent = 100m, TargetDodgePercent = 0m, TargetArmor = 0m,
        MeleeCritPercent = 100m, DeepWoundsRank = 1, ImpaleRank = 2,
        MainHandMinimumDamage = 100m, MainHandMaximumDamage = 100m,
        MainHandSpeedSeconds = 3.5m, AttackPower = 1200m,
        CaptureRepresentativeTimeline = true, RotationMode = "custom",
        CustomRotation = [new() { Action = action }]
    };

    [Fact]
    public void DodgedExecuteKeepsAllExtraRageWithoutRefundingBase()
    {
        var request = Strike("execute");
        request.TargetDodgePercent = 100m;
        var events = new ForeverWarriorSimRunner().Run(request).Batch.RepresentativeRun.Timeline;
        Assert.Contains(events, e => e.AbilityKey == "execute" && e.ResultKey == "dodge");
        var payment = Assert.Single(events, e => e.ResourceKey == "rage");
        Assert.Equal(-15m, payment.Amount);
        Assert.Equal(85m, payment.ResourceTotalAfter);
    }

    [Theory]
    [InlineData(1, 12, 1920)]
    [InlineData(2, 10, 1950)]
    public void ImprovedExecuteConvertsSavedRageIntoDamage(int rank, int cost, int damage)
    {
        var request = Strike("execute");
        request.UseRaidRotation = true;
        request.TalentMode = "tree";
        request.TalentRanks = new()
        {
            ["booming-voice"] = 5, ["cruelty"] = 5, ["lingering-rage"] = 5,
            ["improved-execute"] = rank
        };
        var events = new ForeverWarriorSimRunner().Run(request).Batch.RepresentativeRun.Timeline;
        var payments = events.Where(e => e.ResourceKey == "rage").ToArray();
        Assert.Equal(new decimal?[] { -cost, cost - 100m }, payments.Select(e => e.Amount));
        var hit = Assert.Single(events, e => e.AbilityKey == "execute" && e.Type == CombatEventType.Damage);
        Assert.Equal(2m * damage, hit.Amount);
    }

    [Fact]
    public void DodgedHeroicStrikeRefundsEightyPercentOfReducedSwingCost()
    {
        var request = Strike("heroic-strike");
        request.TargetDodgePercent = 100m;
        request.TalentMode = "tree";
        request.TalentRanks = new() { ["improved-heroic-strike"] = 3 };
        var events = new ForeverWarriorSimRunner().Run(request).Batch.RepresentativeRun.Timeline;
        Assert.Contains(events, e => e.AbilityKey == "heroic-strike" && e.ResultKey == "dodge");
        var rage = events.Where(e => e.ResourceKey == "rage").ToArray();
        Assert.Equal(new decimal?[] { -12m, 9.6m }, rage.Select(e => e.Amount));
        Assert.All(rage, e => Assert.Equal(.1m, e.TimeSeconds));
        Assert.Equal(97.6m, rage.Last().ResourceTotalAfter);
    }

    [Theory]
    [InlineData("execute", 1875, 100)]
    [InlineData("heroic-strike", 557, 15)]
    public void ImpaleAppliesToLandedStrikeIncludingExtraDamage(string ability, int baseDamage, int cost)
    {
        var request = Strike(ability);
        request.UseRaidRotation = true;
        request.TalentMode = "tree";
        request.TalentRanks = new()
        {
            ["deflection"] = 5, ["improved-rend"] = 3, ["improved-tactical-mastery"] = 3,
            ["improved-overpower"] = 2, ["deep-wounds"] = 3, ["impale"] = 2
        };
        var events = new ForeverWarriorSimRunner().Run(request).Batch.RepresentativeRun.Timeline;
        var damage = Assert.Single(events, e => e.AbilityKey == ability && e.Type == CombatEventType.Damage);
        Assert.True(damage.IsCritical);
        Assert.Equal(baseDamage * 2.2m, damage.Amount);
        Assert.Equal(-cost, events.Where(e => e.ResourceKey == "rage").Sum(e => e.Amount));
    }
}
