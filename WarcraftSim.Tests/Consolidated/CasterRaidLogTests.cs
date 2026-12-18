using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Controllers;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class CasterRaidLogTests
{
    [Fact]
    public void ElementalAppliesAncestralKnowledgeBeforeCritAndFlatManaAfterIntellect()
    {
        var request = ElementalPreRaidProfileCatalog.Setup("throughput", "deep-elemental");
        request.Character.Equipment.Items.Clear();
        var stats = request.Character.BaseStats;
        stats.Set("intellect", 300m);
        var talented = ElementalShamanSimRunner.Preview(request);
        Assert.Equal(330m, talented.EffectiveStats.Get("intellect"));
        request.Talents.Ranks.Remove("ancestral-knowledge");
        stats.Set("intellect", 330m);
        request.Talents.EnhancementPointsSpent -= 5;
        var unmodified = ElementalShamanSimRunner.Preview(request);
        Assert.Equal(unmodified.EffectiveStats.Get("spell-critical-chance-percent"),
            talented.EffectiveStats.Get("spell-critical-chance-percent"));

        var raid = ElementalRaidBuild.Create();
        raid.Character.BaseStats.Set("mana", 164m);
        raid.Character.BaseStats.Set("intellect", 364m);
        raid.Character.Equipment.Items.Clear();
        raid.StartingManaPercent = 50m;
        var result = new ElementalShamanSimRunner().Run(raid);
        Assert.Equal(6700m, result.MaximumMana);
        Assert.Equal(3350m, result.Run.Summary.ActorSummaries["shaman"].StartingResources["mana"]);
    }

    [Fact]
    public void BalanceRaidCanMatchObservedManaWithoutChangingIntellect()
    {
        var defaults = new BalanceDruidSimController().Defaults(raid: true);
        var request = Assert.IsType<BalanceDruidSimRequest>(Assert.IsType<OkObjectResult>(defaults.Result).Value);
        request.Character.Equipment.Items.Clear();
        request.Character.BaseStats.Set("intellect", 300m);
        request.Character.BaseStats.Set("mana", -112m);
        var preview = BalanceDruidSimRunner.Preview(request);
        Assert.Equal(330m, preview.EffectiveStats.Get("intellect"));
        Assert.Equal(5914m, preview.MaximumMana);
        request.Character.BaseStats.Set("mana", -6026m);
        Assert.Throws<ArgumentException>(() => BalanceDruidSimRunner.Preview(request));
    }

    [Fact]
    public void ElementalRankFiveSearingHasItsOwnPriceAndLifetime()
    {
        var request = ElementalRaidBuild.Create();
        request.CustomPriority = ["searing-totem", "lightning-bolt"];
        request.SearingTotemRank = 5;
        request.DurationSeconds = 54m;
        var events = new ElementalShamanSimRunner().Run(request).Run.Timeline;
        Assert.Contains(events, e => e.AbilityKey == "searing-totem" && e.Amount == -145m * .75m);
        Assert.Equal(2, events.Count(e => e.Type == CombatEventType.AbilityCastStarted && e.AbilityKey == "searing-totem"));
        request.SearingTotemRank = 4;
        Assert.Throws<ArgumentOutOfRangeException>(() => ElementalShamanSimRunner.Preview(request));
    }

    [Theory]
    [InlineData("troll", 1.05)]
    [InlineData("human", 1)]
    public void ShadowBeastSlayingRequiresBothTrollAndBeast(string race, decimal multiplier)
    {
        var request = ShadowPriestRaidBuild.Create();
        request.Character.Race = race;
        request.DurationSeconds = 10m;
        request.BaseSpellHitPercent = 100m;
        request.SpellCritOverridePercent = 0m;
        var runner = new ShadowPriestSimRunner();
        var baseline = runner.Run(request);
        request.TargetCreatureType = "beast";
        Assert.Equal(baseline.Dps * multiplier, runner.Run(request).Dps, 6);
    }
}
