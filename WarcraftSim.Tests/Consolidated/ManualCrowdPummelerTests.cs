using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ManualCrowdPummelerTests
{
    [Fact]
    public void CatPreservesPendingSwingProgressOnUseAndExpiry()
    {
        var request = FeralCatRaidBuild.Create();
        request.DurationSeconds = 35m;
        request.MaximumMana = 9000m; // No Innervate form transition.
        request.CaptureTimeline = true;
        request.ManualCrowdPummelerAtSeconds = .51m;
        var result = new FeralDruidSimRunner().Run(request);
        var swings = result.Run.Timeline.Where(e => e.Type == CombatEventType.Damage &&
            e.AbilityKey == "feral-auto").Select(e => e.TimeSeconds).ToArray();
        Assert.Equal(.01m, swings[0]);
        Assert.Equal(.51m + .5m / 1.5m, swings[1], 6);
        Assert.Equal(1m / 1.5m, swings[2] - swings[1], 6);
        Assert.Equal(31.01m, swings.First(x => x > 30.51m), 6);
        Assert.Equal(1m, swings[^1] - swings[^2], 6);
        Assert.Equal(50, swings.Length);
    }

    [Fact]
    public void ExternalWindfuryIsOptInAndCanCoexistWithWeaponImbue()
    {
        var cat = FeralCatRaidBuild.Create();
        cat.RaidWindfuryTotem = true;
        var shaman = EnhancementRaidBuild.Create();
        shaman.RaidWindfuryTotem = true;
        var result = new EnhancementShamanSimRunner().Run(shaman);
        Assert.True(result.WindfuryWeaponProcs > 0);
        Assert.True(result.WindfuryTotemProcs > 0);
        Assert.True(new FeralDruidSimRunner().Run(cat).DamageByAbility["windfury-totem-extra"] > 0m);
        cat.RaidWindfuryTotem = false;
        Assert.DoesNotContain("windfury-totem-extra", new FeralDruidSimRunner().Run(cat).DamageByAbility.Keys);
    }

    [Fact]
    public void EnhancementHasteComposesWithFarseerAndRejectsInvalidTimes()
    {
        var request = EnhancementRaidBuild.Create();
        request.WeaponSpeedSeconds = 2m;
        request.DurationSeconds = 10m;
        request.CaptureTimeline = true;
        var runner = new EnhancementShamanSimRunner();
        decimal SecondSwing() => runner.Run(request).Run.Timeline.Where(e =>
            e.Type == CombatEventType.Damage && e.AbilityKey == "main-hand-auto").Skip(1).First().TimeSeconds;
        var normal = SecondSwing();
        request.ManualCrowdPummelerAtSeconds = 1.2m; // After Rage of the Farseer.
        Assert.Equal(1.2m + (normal - 1.2m) / 1.5m, SecondSwing(), 6);
        request.ManualCrowdPummelerAtSeconds = request.DurationSeconds;
        Assert.Throws<ArgumentException>(() => runner.Run(request));
    }
}
