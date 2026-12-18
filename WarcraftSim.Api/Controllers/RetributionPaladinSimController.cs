using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Data.Forever.Paladin;

namespace WarcraftSim.Api.Controllers;

[ApiController]
[Route("api/sim/retribution-paladin")]
public sealed class RetributionPaladinSimController : ControllerBase
{
    // Use the class-wide simulator so catalog, imported and raid builds share validation.
    [HttpGet("defaults")]
    public ForeverClassBuild Defaults([FromQuery] bool raid = false)
    {
        var build = ForeverClassBuildService.Create("paladin");
        if (!raid) return build;
        build.PresetOrigin = null;
        var player = build.Character;
        // WoWSims Forever 7f10bcf, unsealed_wrath.siml, 050050002-503-05233011201301351.
        player.ItemizedTalents = new()
        {
            ["divine-strength"] = 5, ["improved-seals"] = 5, ["holy-conduit"] = 2,
            ["divine-intellect"] = 5, ["precision"] = 3,
            ["benediction"] = 5, ["improved-judgement"] = 2, ["conviction"] = 3,
            ["sanctified-judgement"] = 3, ["unyielding-faith"] = 1, ["seal-of-command"] = 1,
            ["pursuit-of-justice"] = 2, ["sacred-arbiter"] = 1,
            ["two-handed-weapon-specialization"] = 3, ["repentance"] = 1,
            ["vengeance"] = 3, ["champion-of-the-light"] = 5, ["unsealed-wrath"] = 1
        };
        ForeverPaladinClassTalents.Validate(player.ItemizedTalents);
        player.ClassSettings = ForeverClassBuildJson.Element(new
        {
            useRaidRotation = true, seal = "command", secondarySeal = "righteousness",
            executeProportion = .2m, manaRegenPerSecond = 16.5m
        });
        player.Encounter.DurationSeconds = 180;
        player.Encounter.TargetMaximumHealth = 10_000_000;
        player.Encounter.TargetArmor = 3500;
        return build;
    }
}
