using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Druid;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverBalanceTimingTests
{
    private static BalanceDruidSimRequest Current() => new()
    {
        Talents = BalanceTalentTree71427.CreatePreset(),
        UseOmenOfClarity = false, UseInnervate = false, MajorManaPotionCharges = 0,
        BaseSpellHitPercent = 100m, SpellCritPercent = 100m,
        DurationSeconds = 8.1m, CaptureTimeline = true
    };

    [Fact]
    public void SwarmResistsAtApplicationAndTicksFromPullAfterLanding()
    {
        var request = Current();
        request.CustomPriority = ["insect-swarm"];
        request.Talents.Ranks.Remove("natures-reach");
        request.Talents.Ranks["improved-starfire"] = 2;
        request.BaseSpellHitPercent = 0m;
        var runner = new BalanceDruidSimRunner();
        var miss = runner.Run(request);
        Assert.Contains(miss.Run.Timeline, e => e.ResultKey == "miss" && e.TimeSeconds == 0m);
        Assert.DoesNotContain(miss.Run.Timeline, e => e.Type == CombatEventType.AuraApplied);
        Assert.Equal(0m, miss.DamageDone);

        request.BaseSpellHitPercent = 100m;
        var landed = runner.Run(request);
        var ticks = landed.Run.Timeline.Where(e => e.Type == CombatEventType.Damage && e.IsPeriodic);
        Assert.Equal(new decimal[] {2m, 4m, 6m, 8m}, ticks.Select(e => e.TimeSeconds));
        Assert.Equal(0, landed.NaturesGraceProcs);
    }

    [Fact]
    public void GraceStartsAfterTheCritAndShortensBothCastAndGlobalCooldown()
    {
        var request = Current();
        request.CustomPriority = ["moonfire", "insect-swarm", "wrath"];
        var result = new BalanceDruidSimRunner().Run(request);
        var started = result.Run.Timeline.Where(e => e.Type == CombatEventType.AbilityCastStarted).ToList();
        Assert.Equal("moonfire", started[0].AbilityKey);
        Assert.Equal("insect-swarm", started[1].AbilityKey);
        Assert.Equal(1.5m, started[1].TimeSeconds);
        Assert.Equal("wrath", started[2].AbilityKey);
        Assert.Equal(1.35m / 1.1m, started[2].TimeSeconds - started[1].TimeSeconds, 5);
        var wrath = result.Run.Timeline.First(e => e.Type == CombatEventType.AbilityCastCompleted &&
            e.AbilityKey == "wrath");
        Assert.Equal(1.5m / 1.1m, wrath.TimeSeconds - started[2].TimeSeconds, 5);
    }

    [Fact]
    public void EclipseSpendsOnCompletedStarfireAndIgnoresUnfinishedOne()
    {
        var request = Current();
        request.UseMoonfire = request.UseInsectSwarm = false;
        request.DurationSeconds = 5m;
        var result = new BalanceDruidSimRunner().Run(request);
        Assert.Equal(2, result.EclipseChargesGenerated);
        Assert.Equal(1, result.EclipseEmpoweredStarfires);
        var stars = result.Run.Timeline.Where(e => e.AbilityKey == "starfire");
        Assert.Equal(2, stars.Count(e => e.Type == CombatEventType.AbilityCastStarted));
        // Wrath crit at 1.5 seconds, so the queued Starfire sees Eclipse
        // immediately but misses the following batch's Nature's Grace.
        Assert.Equal(4m, Assert.Single(stars, e => e.Type == CombatEventType.AbilityCastCompleted).TimeSeconds);
    }
}
