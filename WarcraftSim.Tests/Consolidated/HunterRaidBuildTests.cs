using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Controllers;
using WarcraftSim.Api.Simulation;

namespace WarcraftSim.Tests.Consolidated;

public sealed class HunterRaidBuildTests
{
    private static T Request<T>(ActionResult<T> result) =>
        Assert.IsType<T>(Assert.IsType<OkObjectResult>(result.Result).Value);

    [Fact]
    public void TypedRaidDefaultsUseTheThreeRangedBuildsAndLeaveHistoricalDefaultsAlone()
    {
        var bm = new BeastMasteryHunterSimController();
        var mm = new MarksmanshipHunterSimController();
        var sv = new SurvivalHunterSimController();
        Assert.False(Request(bm.Defaults()).UseRaidRotation);
        Assert.False(Request(mm.Defaults()).UseRaidRotation);
        Assert.False(Request(sv.Defaults()).UseRaidRotation);

        var cat = Request(bm.Defaults(raid: true));
        var raptor = Request(mm.Defaults(raid: true));
        var solo = Request(sv.Defaults(raid: true));
        Assert.True(cat.UseRaidRotation && cat.PetEnabled);
        Assert.Equal("cat", cat.PetFamily);
        Assert.Equal(1.6m, cat.Tuning.PetSwingSeconds);
        Assert.True(raptor.UseRaidRotation && raptor.HasPet);
        Assert.Equal("raptor", raptor.PetFamily);
        Assert.Equal(2m, raptor.PetTuning.PetSwingSeconds);
        Assert.True(solo.UseRaidRotation);
        Assert.Equal("ranged", solo.CombatMode);
        Assert.False(solo.HasPet);
        Assert.Equal(1, solo.Talents.Rank("lone-wolf"));
        HunterRaidBuilds.Validate(cat);
        HunterRaidBuilds.Validate(raptor);
        HunterRaidBuilds.Validate(solo);
    }

    // WoWSims Forever 7f10bcf, ui/specs/hunter/dps/builds. Pin named ranks
    // independently of the row-major decoder, including all off-tree abilities.
    [Theory]
    [InlineData("beast-mastery", 31, 20, 0, "deadly-aspects:5 endurance-training:3 focused-fire:2 " +
        "bestial-swiftness:1 unleashed-fury:5 ferocity:5 summon-hawk:1 intimidation:1 bestial-discipline:2 " +
        "frenzy:5 bestial-wrath:1 lethal-attacks:5 improved-stings:3 careful-aim:5 improved-arcane-shot:2 " +
        "trueshot-aura:1 mortal-shots:4")]
    [InlineData("marksmanship", 7, 39, 5, "deadly-aspects:5 focused-fire:2 lethal-attacks:5 improved-stings:3 " +
        "efficiency:5 careful-aim:5 rapid-killing:2 improved-arcane-shot:5 trueshot-aura:1 mortal-shots:5 " +
        "rapid-recuperation:2 ranged-weapon-specialization:5 sniper-shot:1 improved-tracking:5")]
    [InlineData("survival", 3, 19, 29, "deadly-aspects:3 lethal-attacks:5 improved-stings:1 careful-aim:5 " +
        "improved-arcane-shot:3 lone-wolf:1 trueshot-aura:1 mortal-shots:3 improved-tracking:5 deflection:2 " +
        "entrapment:2 savage-strikes:2 survivalist:5 improved-wing-clip:3 surefooted:3 resourcefulness:2 " +
        "expose-prey:1 lightning-reflexes:4")]
    public void EveryRankMatchesTheReferenceAndPassesItemizedValidation(string spec, int bm, int mm, int sv,
        string expected)
    {
        var ranks = spec switch
        {
            "beast-mastery" => HunterRaidBuilds.BeastMastery().Talents.Ranks,
            "marksmanship" => HunterRaidBuilds.Marksmanship().Talents.Ranks,
            _ => HunterRaidBuilds.Survival().Talents.Ranks
        };
        Assert.Equal(51, ranks.Values.Sum());
        Assert.Equal(expected.Split(' ').Order(), ranks.Select(pair => $"{pair.Key}:{pair.Value}").Order());
        var payload = JsonSerializer.SerializeToElement(new
        {
            ranks, beastMasteryPointsSpent = bm, marksmanshipPointsSpent = mm, survivalPointsSpent = sv
        });
        Assert.IsType<OkObjectResult>(new ForeverSoloTalentController().ValidateItemized("hunter", spec, payload));
    }

    [Fact]
    public void HunterTalentPositionsAreUniqueAndUseTheirCurrentTierGates()
    {
        var result = new ForeverSoloTalentController().Catalog("hunter", "beast-mastery");
        var catalog = JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(result).Value);
        var entries = catalog.GetProperty("talents").EnumerateArray().ToArray();
        var cells = new HashSet<(string? Tree, int Row, int Column)>();
        foreach (var entry in entries)
        {
            var row = entry.GetProperty("row").GetInt32();
            var column = entry.GetProperty("column").GetInt32();
            Assert.True(cells.Add((entry.GetProperty("tree").GetString(), row, column)));
            Assert.Equal((row - 1) * 5, entry.GetProperty("requiredEarlierPoints").GetInt32());
            switch (entry.GetProperty("key").GetString())
            {
                case "improved-revive-pet": Assert.Equal((2, 3), (row, column)); break;
                case "pathfinding": Assert.Equal((3, 1), (row, column)); break;
                case "trueshot-aura": Assert.Equal((4, 2), (row, column)); break;
            }
        }
        Assert.Equal(50, cells.Count);
    }

    [Fact]
    public void EditedBuildsCannotUnlockTrueshotFromLateRowsOrInventAggregatePoints()
    {
        var bm = HunterRaidBuilds.BeastMastery();
        bm.Talents.Ranks.Remove("improved-arcane-shot");
        Assert.Throws<ArgumentException>(() => HunterRaidBuilds.Validate(bm));
        var mm = HunterRaidBuilds.Marksmanship();
        mm.Talents.BeastMasteryPointsSpent--;
        Assert.Throws<ArgumentException>(() => HunterRaidBuilds.Validate(mm));
    }

    [Fact]
    public void RemovingAPrerequisiteIsRejectedByBothItemizationAndExecution()
    {
        var request = HunterRaidBuilds.Marksmanship();
        request.Talents.Ranks.Remove("trueshot-aura");
        request.Talents.Ranks["barrage"] = 1;
        var payload = JsonSerializer.SerializeToElement(new { ranks = request.Talents.Ranks });
        Assert.IsType<BadRequestObjectResult>(
            new ForeverSoloTalentController().ValidateItemized("hunter", "marksmanship", payload));
        Assert.Throws<ArgumentException>(() => new MarksmanshipHunterSimRunner().Run(request));
    }
}
