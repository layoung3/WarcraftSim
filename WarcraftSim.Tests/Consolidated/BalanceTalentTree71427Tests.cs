using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Controllers;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Data.Forever.Druid;

namespace WarcraftSim.Tests.Consolidated;

public sealed class BalanceTalentTree71427Tests
{
    [Fact]
    public void CurrentRanksAreOptInAndDoNotConvertLegacyBuilds()
    {
        var api = new BalanceDruidSimController();
        var old = Assert.IsType<BalanceDruidSimRequest>(Assert.IsType<OkObjectResult>(api.Defaults().Result).Value);
        var current = Assert.IsType<BalanceDruidSimRequest>(Assert.IsType<OkObjectResult>(api.Defaults(true).Result).Value);
        Assert.False(old.Talents.UseBuild71427);
        Assert.True(current.Talents.UseBuild71427);
        current.Talents.Validate();
        Assert.Equal(31, current.Talents.Ranks.Values.Sum());
        old.Talents.UseBuild71427 = true;
        Assert.Throws<ArgumentException>(() => old.Talents.Validate());
        Assert.Equal(5, old.Talents.Rank("improved-wrath"));
        Assert.Equal(0, old.Talents.Rank("starlight-wrath"));
    }

    [Fact]
    public void RaidPresetUsesTheFullBuildAndTrainerStarfire()
    {
        var result = new BalanceDruidSimController().Defaults(raidBuild: true);
        var profile = Assert.IsType<BalanceDruidSimRequest>(Assert.IsType<OkObjectResult>(result.Result).Value);
        profile.Talents.Validate();
        Assert.Equal(51, profile.Talents.Ranks.Values.Sum());
        var book = ForeverBalanceDruidSpellbook.Create(profile.Talents, profile.Tuning, 0m);
        Assert.Equal(236.25m, book.Single(a => a.Key == "starfire").ResourceCosts.Single().Amount);
        Assert.Equal(45m, book.Single(a => a.Key == "wrath").ResourceCosts.Single().Amount);
        Assert.True(new BalanceDruidSimRunner().Run(profile).EclipseEmpoweredStarfires > 0);
    }

    [Fact]
    public void CurrentImprovedStarfireAllowsTwoRanksWithoutChangingCastTime()
    {
        var t = BalanceTalentTree71427.CreatePreset();
        t.Ranks["improved-starfire"] = 2;
        t.BalancePointsSpent += 2;
        t.Validate();
        var spell = ForeverBalanceDruidSpellbook.Create(t, new(), 0m).Single(a => a.Key == "starfire");
        Assert.Equal(3m, spell.CastTimeSeconds);
        t.Ranks["improved-starfire"]++;
        t.BalancePointsSpent++;
        Assert.Throws<ArgumentException>(() => t.Validate());
    }

    [Fact]
    public void PrerequisitesAndEarlierTierPointsAreIndependentOfTotalSpent()
    {
        var t = BalanceTalentTree71427.CreatePreset();
        t.Ranks["moon-and-stars"]--;
        t.Ranks["improved-starfire"] = 1;
        Assert.Contains("moon-and-stars", Assert.Throws<ArgumentException>(() => t.Validate()).Message);
        t = BalanceTalentTree71427.CreatePreset();
        t.Ranks.Remove("genesis");
        t.Ranks.Remove("starlight-wrath");
        t.BalancePointsSpent -= 10;
        Assert.Contains("earlier tiers", Assert.Throws<ArgumentException>(() => t.Validate()).Message);
    }

    [Fact]
    public void GenesisAffectsTicksAndMoonAndStarsAffectsBothMoonfireComponents()
    {
        var t = BalanceTalentTree71427.CreatePreset();
        var effects = ForeverBalanceDruidSpellbook.Create(t, new(), 0m)
            .SelectMany(a => a.Effects).ToDictionary(e => e.Key);
        Assert.Equal(139.6m * 1.1m * 1.1m, effects["moonfire-impact"].MinimumValue);
        Assert.Equal(60m * 1.1m * 1.1m * 1.1m, effects["moonfire-tick"].MinimumValue);
        Assert.Equal(31m * 1.1m * 1.1m, effects["insect-swarm-tick"].MinimumValue);
        Assert.Equal(10m, effects["moonfire-impact"].BonusCriticalChancePercent);
        Assert.Equal(10m, effects["moonfire-tick"].BonusCriticalChancePercent);
    }

    [Theory]
    [InlineData(1, 7, 170)]
    [InlineData(2, 13, 330)]
    [InlineData(3, 20, 500)]
    public void EclipseUsesRankSpecificCritAndMilliseconds(int rank, int crit, int milliseconds)
    {
        var t = BalanceTalentTree71427.CreatePreset();
        t.Ranks["eclipse"] = rank;
        t.Ranks.Remove("moonkin-form");
        t.BalancePointsSpent = t.Ranks.Values.Sum();
        t.Validate();
        var wrath = ForeverBalanceDruidSpellbook.Create(t, new(), 0m).Single(a => a.Key == "wrath");
        Assert.Equal((decimal)crit, wrath.Effects.Single().BonusCriticalChancePercent);
        Assert.Equal(milliseconds / 1000m, BalanceTalentTree71427.EclipseCastReduction(rank));
    }

    [Fact]
    public void EclipseOnlyChargesOnLandedWrath()
    {
        var request = new BalanceDruidSimRequest
        {
            Talents = BalanceTalentTree71427.CreatePreset(),
            CustomPriority = ["wrath"], DurationSeconds = 12m,
            BaseSpellHitPercent = 0m, UseOmenOfClarity = false
        };
        request.Talents.Ranks.Remove("natures-reach");
        request.Talents.Ranks["improved-starfire"] = 2;
        var missed = new BalanceDruidSimRunner().Run(request);
        Assert.Equal(0, missed.EclipseChargesGenerated);
        request.BaseSpellHitPercent = 100m;
        var landed = new BalanceDruidSimRunner().Run(request);
        Assert.Equal(4, landed.EclipseChargesGenerated);
    }
}
