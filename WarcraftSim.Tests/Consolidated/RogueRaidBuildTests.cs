using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Controllers;
using WarcraftSim.Api.Simulation;

namespace WarcraftSim.Tests.Consolidated;

public sealed class RogueRaidBuildTests
{
    private readonly RogueSimController _controller = new();

    private RogueSimRequest Defaults(string spec, bool raid = true) =>
        Assert.IsType<RogueSimRequest>(Assert.IsType<OkObjectResult>(_controller.Defaults(spec, raid).Result).Value);

    // Nonzero ranks read independently from WoWSims Forever 7f10bcf's rogue.json
    // and presets.ts. Reordering our catalog must not silently change a build.
    [Theory]
    [InlineData("assassination", 31, 19, 1, "dagger",
        "malice:5 ruthlessness:3 improved-slice-and-dice:3 vigor:1 blood-splatter:1 lethality:2 vile-poisons:3 " +
        "cold-blood:1 improved-poisons:2 relentless-strikes:5 venom:1 seal-fate:3 mutilate:1 coup-de-grace:3 " +
        "efficient-strikes:2 puncturing-wounds:3 precision:3 endurance:2 composure:2 flawless-execution:1 aggression:3 opportunity:1")]
    [InlineData("combat", 16, 35, 0, "sword",
        "malice:5 ruthlessness:3 improved-slice-and-dice:3 vigor:2 lethality:2 cold-blood:1 coup-de-grace:3 " +
        "efficient-strikes:2 deflection:1 precision:3 improved-sprint:2 endurance:2 composure:2 flawless-execution:1 " +
        "weapon-expertise:2 aggression:3 dual-wield-specialization:2 blade-flurry:1 hack-and-slash:5 flash-of-steel:5 adrenaline-rush:1")]
    [InlineData("subtlety", 12, 8, 31, "dagger",
        "malice:5 ruthlessness:3 improved-slice-and-dice:3 blood-splatter:1 coup-de-grace:3 efficient-strikes:2 precision:3 " +
        "master-of-deception:2 opportunity:5 dirty-deeds:2 camouflage:1 dirty-tricks:2 initiative:3 premeditation:1 " +
        "serrated-blades:3 elusiveness:2 ghostly-strike:1 quick-getaway:1 preparation:1 hemorrhage:1 boot-knife:5 death-mark:1")]
    public void RaidDefaultsMatchAllRanksAndPassPrecombatValidation(string spec, int assassination, int combat,
        int subtlety, string weapon, string expected)
    {
        var request = Defaults(spec);
        Assert.Equal(weapon, request.MainHandWeaponType);
        Assert.Equal(weapon, request.OffHandWeaponType);
        var build = request.Talents;
        Assert.Equal(assassination, build.AssassinationPointsSpent);
        Assert.Equal(combat, build.CombatPointsSpent);
        Assert.Equal(subtlety, build.SubtletyPointsSpent);
        Assert.Equal(51, build.Ranks.Values.Sum());
        Assert.Equal(expected.Split(' ').Order(), build.Ranks.Select(pair => $"{pair.Key}:{pair.Value}").Order());
        Assert.IsType<OkObjectResult>(_controller.ValidateRaid(request));
        Assert.False(Defaults(spec, raid: false).UseRaidRotation);
    }

    [Fact]
    public async Task InvalidEditedPrerequisiteFailsInBothPreviewAndExecution()
    {
        var edited = Defaults("subtlety");
        edited.Talents.Ranks.Remove("preparation");
        edited.Talents.Ranks["camouflage"]++;
        Assert.IsType<BadRequestObjectResult>(_controller.ValidateRaid(edited));
        Assert.IsType<BadRequestObjectResult>((await _controller.Run(edited, default)).Result);
        Assert.Equal(1, Defaults("subtlety").Talents.Rank("preparation"));
    }
}
