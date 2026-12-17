using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Abilities.Warrior;
using WarcraftSim.Data.Forever.Combat;

namespace WarcraftSim.Tests.Consolidated;

public sealed class WarriorRaidRageTests
{
    private static WarriorSimRequest Raid() => new()
    {
        Preset = "arms", UseRaidRotation = true, TalentMode = "tree", Iterations = 1,
        DurationSeconds = 11, ExecutePhaseDurationSeconds = 0, TargetLevel = 60,
        TargetDodgePercent = 0, TargetParryPercent = 0, MeleeHitPercent = 100,
        CaptureRepresentativeTimeline = true, StartingStance = "battle",
        UseHeroicStrike = false, UseBloodrage = false, StartingRage = 0
    };

    [Fact]
    public void AngerManagementUsesRegenEffectInsteadOfTooltipDummies()
    {
        var request = Raid();
        request.TalentRanks = new()
        {
            ["deflection"] = 5, ["improved-tactical-mastery"] = 3,
            ["improved-overpower"] = 2, ["anger-management"] = 1
        };
        var events = new ForeverWarriorSimRunner().Run(request).Batch.RepresentativeRun.Timeline;
        var gains = events.Where(e => e.AbilityKey == "anger-management" &&
            e.Type == CombatEventType.ResourceChanged).ToArray();
        Assert.Equal(new[] { 5m, 10m }, gains.Select(e => e.TimeSeconds));
        Assert.All(gains, e => Assert.Equal(1.5m, e.Amount));
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 15)]
    [InlineData(2, 20)]
    [InlineData(3, 25)]
    public void TacticalMasteryCapsRageAndUsesSharedStanceCooldown(int rank, int cap)
    {
        var stance = ForeverWarriorStanceFactory.Create("battle-stance", rank, 10m, useRaidRotation: true);
        var effect = Assert.Single(stance.Effects, e => e.Key == "retain-rage");
        Assert.Equal(cap, effect.MinimumValue);
        Assert.Equal(cap, effect.MaximumValue);
        Assert.Equal(1m, stance.SharedCooldownSeconds);
        Assert.True(stance.IsOffGlobalCooldown);
    }

    [Theory]
    [InlineData(0, 3.46)]
    [InlineData(1, 3.806)]
    [InlineData(5, 5.19)]
    public void OffHandSpecializationScalesBothHalvesOfCritGrant(int rank, double expected)
    {
        var off = ForeverWarriorAutoAttackFactory.CreateDualWieldOffHand(
            "off-hand-auto", "OH", 50m, 50m, 2m, "skill", rank);
        var grant = Assert.Single(off.ResourceGenerations);
        Assert.Equal((decimal)expected, grant.AmountPerLandedSwing);
        Assert.Equal((decimal)expected, grant.CriticalBonusAmountPerLandedSwing);
        Assert.Equal(1m, grant.CriticalMultiplier);
    }

    [Fact]
    public void ImprovedBloodrageScalesUpfrontAndTenPeriodicGains()
    {
        var request = Raid();
        request.DurationSeconds = 30;
        request.UseBloodrage = true;
        request.TalentRanks["improved-bloodrage"] = 2;
        var events = new ForeverWarriorSimRunner().Run(request).Batch.RepresentativeRun.Timeline;
        var gains = events.Where(e => e.AbilityKey == "bloodrage" &&
            e.Type == CombatEventType.ResourceChanged && e.ResourceKey == "rage").ToArray();
        var upfront = Assert.Single(gains, e => e.EffectKey == "immediate-rage");
        Assert.Equal(15m, upfront.Amount);
        Assert.Equal(upfront.TimeSeconds + 10m, gains[^1].TimeSeconds);
        Assert.Equal(11, gains.Length);
        Assert.All(gains.Skip(1), e => Assert.Equal(1.5m, e.Amount));
    }

    [Theory]
    [InlineData("rend", 8)]
    [InlineData("slam", 12)]
    public void AvoidedApplicationRefundsEightyPercentOnce(string key, int refund)
    {
        var request = Raid();
        request.DurationSeconds = 2;
        request.RotationMode = "custom";
        request.CustomRotation = [new() { Action = key }];
        request.UseSlam = true;
        request.StartingRage = 20;
        request.TargetDodgePercent = 100;
        var events = new ForeverWarriorSimRunner().Run(request).Batch.RepresentativeRun.Timeline;
        var first = events.First(e => e.AbilityKey == key && e.Type == CombatEventType.Damage);
        Assert.Equal("dodge", first.ResultKey);
        Assert.Equal(refund, Assert.Single(events, e =>
            e.AbilityKey == key + "-refund" && e.TimeSeconds == first.TimeSeconds).Amount);
    }

    [Theory]
    [InlineData("windfury-totem-extra", true)]
    [InlineData("weaponmaster-sword-extra", true)]
    [InlineData("whirlwind", false)]
    public void UnbridledWrathRecognizesExtraSwings(string key, bool eligible)
    {
        var context = new SimulationContext(new SimulationRunOptions { Seed = 12345 });
        var warrior = new SimulationActorState { Key = "warrior", TeamKey = "raid" };
        warrior.InitializeHealth(5000m);
        warrior.AddResource(new ResourceState("rage", 100m, 0m));
        context.AddActor(warrior);
        var processor = new WarriorRageTalentProcessor(5, useRaidRotation: true);
        for (int i = 0; i < 30; i++)
            processor.Process(context, new CombatEvent
            {
                Type = CombatEventType.Damage, AbilityKey = key, SourceActorKey = warrior.Key,
                WeaponHandKey = "main-hand", Amount = 50m
            });
        Assert.Equal(eligible, warrior.Resources["rage"].Current > 0m);
    }
}
