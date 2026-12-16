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
    public ActionResult<BalanceDruidSimRequest> Defaults([FromQuery] bool build71427 = false)
    {
        var request = new BalanceDruidSimRequest();
        if (build71427)
        {
            request.Talents = BalanceTalentTree71427.CreatePreset();
            request.UseSpiritBasedManaRegen = true;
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
