using WarcraftSim.Api.Simulation;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageReportingTests
{
    [Fact]
    public void ReportsPersonalCooldownsIndependentlyOfTimelineCapture()
    {
        var request = MageSimRequest.CreatePreset("fire");
        request.DurationSeconds = 10;
        request.CaptureTimeline = false;
        var result = new MageSimRunner().Run(request);
        Assert.Equal(480m, result.CooldownsByAbility["evocation"]);
        Assert.Equal(8m - request.Talents.Rank("improved-fire-blast"), result.CooldownsByAbility["fire-blast"]);
        Assert.DoesNotContain("fireball", result.CooldownsByAbility.Keys);
    }
}
