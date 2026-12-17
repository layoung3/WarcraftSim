using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Controllers;
using WarcraftSim.Api.Simulation;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverWarriorRaidPresetTests
{
    private static WarriorSimRequest ReadPreset(string id)
    {
        var result = Assert.IsType<OkObjectResult>(new WarriorSimulationController().TalentCatalog());
        var data = JsonSerializer.SerializeToElement(result.Value, JsonSerializerOptions.Web);
        var preset = data.GetProperty("raidPresets").EnumerateArray().Single(p => p.GetProperty("id").GetString() == id);
        return preset.Deserialize<WarriorSimRequest>(JsonSerializerOptions.Web)!;
    }

    [Theory]
    [InlineData("arms", 32, 18, 1)]
    [InlineData("fury-2h", 20, 31, 0)]
    [InlineData("fury-dual", 18, 33, 0)]
    public void RaidBuildsCanBeSubmittedDirectly(string id, int arms, int fury, int protection)
    {
        var request = ReadPreset(id);
        Assert.True(request.UseRaidRotation);
        Assert.Equal("tree", request.TalentMode);
        Assert.Equal("automatic", request.RotationMode);
        Assert.Equal(id == "arms" ? "arms" : "fury", request.Preset);
        Assert.Equal(id == "fury-dual", request.DualWield);
        Assert.Equal(!request.DualWield, request.IsTwoHanded);
        Assert.Equal(!request.DualWield, request.UseSlam);
        Assert.Equal(id == "arms", request.UseRend);
        Assert.True(request.EnableStanceDancing);
        Assert.Equal("berserker", request.StartingStance);
        Assert.Equal(1m, request.StanceSwitchGlobalCooldownSeconds);
        Assert.Equal(25m, request.MaximumRageForOverpowerDance);
        Assert.Equal(50m, request.HeroicStrikeMinimumRage);
        Assert.Equal(36m, request.ExecutePhaseDurationSeconds);
        ForeverWarriorTalentCatalog.Validate(request);
        var ranks = request.TalentRanks;
        int Total(string tree) => ForeverWarriorRaidTalents.Talents.Where(t => t.Tree == tree)
            .Sum(t => ranks.GetValueOrDefault(t.Id));
        Assert.Equal((arms, fury, protection), (Total("arms"), Total("fury"), Total("protection")));
        Assert.Equal(51, ranks.Values.Sum());
        Assert.Equal(3, ranks["improved-tactical-mastery"]);
        Assert.Equal(1, ranks["reckless-swings"]);
        Assert.Equal(1, ranks[id == "arms" ? "mortal-strike" : "bloodthirst"]);
        Assert.Equal(id == "fury-2h" ? 1 : 0, ranks.GetValueOrDefault("gore-drinker"));
        Assert.Equal(id == "fury-dual" ? 5 : 0, ranks.GetValueOrDefault("dual-wield-specialization"));
        Assert.Equal(id == "arms" ? 0 : 2, ranks.GetValueOrDefault("improved-whirlwind"));
        Assert.Equal(id == "arms" ? 0 : 3, ranks.GetValueOrDefault("flurry"));
        request.Iterations = 1;
        request.DurationSeconds = 25;
        new ForeverWarriorSimRunner().Run(request);
    }

    [Theory]
    [InlineData("arms", "improved-tactical-mastery", "deflection", "Anger Management")]
    [InlineData("arms", "deep-wounds", "deflection", "Impale")]
    [InlineData("arms", "sweeping-strikes", "deflection", "Mortal Strike")]
    [InlineData("fury-2h", "blood-craze", "booming-voice", "Gore Drinker")]
    [InlineData("fury-dual", "death-wish", "booming-voice", "Bloodthirst")]
    public void EarlierPointsCannotReplaceRequiredTalent(string id, string prerequisite, string replacement, string name)
    {
        var request = ReadPreset(id);
        request.TalentRanks[prerequisite]--;
        request.TalentRanks[replacement] = 1;
        Assert.Contains(name, Assert.Throws<ArgumentException>(() => ForeverWarriorTalentCatalog.Validate(request)).Message);
    }

    [Fact]
    public void SoloBuilderSharesPresetsAndUsesTheMatchingPrerequisiteRules()
    {
        var builder = new ForeverWarriorBuilderController();
        var result = Assert.IsType<OkObjectResult>(builder.Talents());
        var data = JsonSerializer.SerializeToElement(result.Value, JsonSerializerOptions.Web);
        var raid = data.GetProperty("raidTalents").EnumerateArray().ToDictionary(t => t.GetProperty("key").GetString()!);
        var previous = data.GetProperty("talents").EnumerateArray().ToDictionary(t => t.GetProperty("key").GetString()!);
        Assert.Equal(3, raid["anger-management"].GetProperty("enginePrerequisiteRank").GetInt32());
        Assert.Equal(5, previous["anger-management"].GetProperty("enginePrerequisiteRank").GetInt32());
        Assert.Equal(3, raid["impale"].GetProperty("enginePrerequisiteRank").GetInt32());
        Assert.Equal(1, previous["impale"].GetProperty("enginePrerequisiteRank").GetInt32());
        var presets = data.GetProperty("raidPresets").EnumerateArray().ToArray();
        Assert.Equal(3, presets.Length);
        foreach (var preset in presets)
        {
            var request = preset.Deserialize<WarriorSimRequest>(JsonSerializerOptions.Web)!;
            Assert.IsType<OkObjectResult>(builder.Validate(request));
            Assert.IsType<OkObjectResult>(builder.Prepare(new() { Warrior = request }));
            request.TalentRanks["improved-tactical-mastery"] = 2;
            Assert.IsType<BadRequestObjectResult>(builder.Validate(request));
        }
    }

    [Fact]
    public void RaidTreeDoesNotChangeExistingSaveRules()
    {
        var request = new WarriorSimRequest { TalentMode = "tree",
            TalentRanks = new() { ["deflection"] = 5, ["improved-tactical-mastery"] = 5 } };
        ForeverWarriorTalentCatalog.Validate(request);
        request.UseRaidRotation = true;
        Assert.Throws<ArgumentException>(() => ForeverWarriorTalentCatalog.Validate(request));
        var current = ForeverWarriorRaidTalents.Talents;
        Assert.Equal(53, current.Count);
        Assert.Equal(current.Count, current.DistinctBy(t => (t.Tree, t.Row, t.Column)).Count());
    }
}
