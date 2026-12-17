using System.Text.Json;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class WarriorRaidRotationTests
{
    private static WarriorSimRequest Build(string id)
    {
        var preset = ForeverWarriorRaidTalents.Presets.Single(p => p.Id == id);
        var r = JsonSerializer.SerializeToElement(preset).Deserialize<WarriorSimRequest>()!;
        r.DurationSeconds = 180;
        r.Seed = 41001;
        r.Iterations = 1;
        r.CaptureRepresentativeTimeline = true;
        r.AttackPower = 1200;
        r.MeleeCritPercent = 10.5m;
        r.MeleeHitPercent = 10;
        r.MaximumHealth = 10000;
        r.MainHandWeaponType = "axe";
        r.MainHandSpeedSeconds = r.DualWield ? 2.6m : 3.7m;
        r.OffHandSpeedSeconds = 2.3m;
        r.RaidBuffIds = ["battle-shout", "blessing-of-might", "leader-of-the-pack"];
        r.ConsumableIds = ["elixir-of-giants", "elixir-of-the-mongoose"];
        r.BossDebuffIds = ["sunder-armor", "faerie-fire", "curse-of-recklessness"];
        return r;
    }

    [Theory]
    [InlineData("arms")]
    [InlineData("fury-2h")]
    [InlineData("fury-dual")]
    public void RaidPrioritiesRespectStanceAndExecuteWindows(string id)
    {
        var r = Build(id);
        var runner = new ForeverWarriorSimRunner();
        var result = runner.Run(r);
        Assert.Equal(result.MeanDps, runner.Run(r).MeanDps);
        Assert.Empty(r.MajorCooldowns);
        Assert.Equal(1522m, result.EffectiveCharacterStats["attack-power"]);
        Assert.Equal(240m, result.EffectiveBossArmor);
        var events = result.Batch.RepresentativeRun.Timeline;
        var casts = events.Where(e => e.Type == CombatEventType.AbilityCastStarted).ToArray();
        Assert.Contains(casts, e => e.AbilityKey == (id == "arms" ? "mortal-strike" : "bloodthirst"));
        Assert.Contains(casts, e => e.AbilityKey == "whirlwind");
        Assert.Contains(casts, e => e.AbilityKey == "execute");
        Assert.DoesNotContain(casts, e => e.AbilityKey == "execute" && e.TimeSeconds < 144);
        Assert.Equal(id != "fury-dual", casts.Any(e => e.AbilityKey == "slam"));
        Assert.Equal(id != "fury-2h", casts.Any(e => e.AbilityKey == "spearing-strike"));
        Assert.Equal(id == "arms", casts.Any(e => e.AbilityKey == "rend"));
        if (id != "arms")
            Assert.InRange(Assert.Single(casts, e => e.AbilityKey == "death-wish").TimeSeconds, 150m, 180m);
        var battle = false;
        decimal lastChange = -1m;
        foreach (var e in casts)
        {
            if (e.AbilityKey is "enter-battle-stance" or "enter-berserker-stance")
            {
                Assert.True(e.TimeSeconds >= lastChange + 1m);
                lastChange = e.TimeSeconds;
                battle = e.AbilityKey == "enter-battle-stance";
            }
            if (e.AbilityKey is "rend" or "spearing-strike" or "overpower") Assert.True(battle);
            if (e.AbilityKey is "whirlwind" or "berserker-rage") Assert.False(battle);
        }
        Assert.All(events.Where(e => e.ResourceKey == "rage" && e.ResourceTotalAfter.HasValue),
            e => Assert.InRange(e.ResourceTotalAfter!.Value, 0m, 100m));
    }

    [Theory]
    [InlineData("arms", 1)]
    [InlineData("fury-2h", 1.5)]
    public void SwingHasteDoesNotShortenSlam(string id, double seconds)
    {
        var r = Build(id);
        r.MeleeHastePercent = 30;
        var events = new ForeverWarriorSimRunner().Run(r).Batch.RepresentativeRun.Timeline;
        var completed = events.Where(e => e.AbilityKey == "slam" && e.Type == CombatEventType.AbilityCastCompleted);
        Assert.NotEmpty(completed);
        foreach (var cast in completed)
        {
            var start = Assert.Single(events, e => e.Type == CombatEventType.AbilityCastStarted &&
                e.AbilityExecutionId == cast.AbilityExecutionId);
            Assert.Equal((decimal)seconds, cast.TimeSeconds - start.TimeSeconds, 10);
        }
    }

    [Fact]
    public void ExplicitCooldownAndHealthScheduleOverrideAutomaticDefaults()
    {
        var r = Build("fury-dual");
        r.MajorCooldowns = [new() { AbilityKey = "death-wish", Mode = "at-times", PlannedUseSeconds = [35m] }];
        r.TargetHealthMilestones = [new() { TimeSeconds = 90m, HealthPercent = 20m }];
        r.UseHeroicStrike = false;
        var events = new ForeverWarriorSimRunner().Run(r).Batch.RepresentativeRun.Timeline;
        var casts = events.Where(e => e.Type == CombatEventType.AbilityCastStarted);
        Assert.InRange(Assert.Single(casts, e => e.AbilityKey == "death-wish").TimeSeconds, 35m, 50m);
        Assert.Contains(casts, e => e.AbilityKey == "execute" && e.TimeSeconds is >= 90m and < 144m);
        Assert.DoesNotContain(events, e => e.AbilityKey == "heroic-strike");
    }

    [Fact]
    public void ImprovedRendCanCritWithImpaleOnEachTick()
    {
        var r = Build("arms");
        r.StartingStance = "battle";
        r.StartingRage = 100;
        r.MeleeCritPercent = 90;
        r.TargetDodgePercent = 0;
        r.TargetLevel = 60;
        r.RotationMode = "custom";
        r.CustomRotation = [new() { Action = "rend", MinimumRage = 100m }];
        r.DurationSeconds = 18;
        r.UseHeroicStrike = false;
        r.ImmediateOpeningSwing = false;
        var events = new ForeverWarriorSimRunner().Run(r).Batch.RepresentativeRun.Timeline;
        var crits = events.Where(e => e.AbilityKey == "rend" && e.IsPeriodic && e.IsCritical).ToArray();
        Assert.NotEmpty(crits);
        Assert.All(crits, e => Assert.Equal((21m + 1522m * .02m) * 1.35m * 1.06m * 2.2m, e.Amount!.Value, 10));
    }
}
