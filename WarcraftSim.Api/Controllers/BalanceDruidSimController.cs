using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Druid;

namespace WarcraftSim.Api.Controllers;

[ApiController]
[Route("api/sim/balance-druid")]
public sealed class BalanceDruidSimController : ControllerBase
{
    [HttpGet("defaults")]
    public ActionResult<BalanceDruidSimRequest> Defaults([FromQuery] bool build71427 = false, [FromQuery] bool raidBuild = false,
        [FromQuery] bool raid = false)
    {
        var request = new BalanceDruidSimRequest();
        raidBuild |= raid;
        if (build71427 || raidBuild)
        {
            request.Talents = BalanceTalentTree71427.CreatePreset();
            request.UseSpiritBasedManaRegen = true;
        }
        if (raidBuild)
        {
            // 33/0/18 single-target build used by the matched Patchwerk run.
            request.Talents.BalancePointsSpent = 33;
            request.Talents.RestorationPointsSpent = 18;
            request.Talents.Ranks["dreamstate"] = 2;
            request.Talents.Ranks["natures-focus"] = 5;
            request.Talents.Ranks["heart-of-the-wild"] = 5;
            request.Talents.Ranks["naturalist"] = 5;
            request.Talents.Ranks["reflection"] = 3;
            request.Tuning.StarfireMana = 315m;
            request.Tuning.StarfireDamage = 477.4m;
            request.UseRaidRotation = true;
            request.ProjectileDistanceYards = 20m;
            request.DurationSeconds = 180m;
            request.TargetMaximumHealth = 10_000_000m;
        }
        return Ok(request);
    }

    [HttpPost("run")]
    public async Task<ActionResult<BalanceDruidSimResponse>> Run([FromBody] BalanceDruidSimRequest request,
        CancellationToken token)
    {
        if(request is null)return BadRequest(new {Error="Balance Druid setup required."});
        try{return Ok(await Task.Run(()=>new BalanceDruidSimRunner().Run(request,token),token));}
        catch(ArgumentException ex){return BadRequest(new {Error=ex.Message});}
        catch(SimulationEventLimitExceededException ex){return UnprocessableEntity(new {Error=ex.Message});}
    }
}
