using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Controllers;

[ApiController]
[Route("api/sim/rogue")]
public sealed class RogueSimController : ControllerBase
{
    [HttpGet("defaults")]
    public ActionResult<RogueSimRequest> Defaults([FromQuery] string spec = "assassination",
        [FromQuery] bool raid = false)
    {
        if (spec is not ("assassination" or "combat" or "subtlety"))
            return BadRequest(new { Error = "Select assassination, combat, or subtlety." });
        return Ok(raid ? RogueRaidBuilds.Create(spec) : RogueSimRequest.CreatePreset(spec));
    }

    [HttpPost("validate-raid")]
    public IActionResult ValidateRaid([FromBody] RogueSimRequest request)
    {
        if (request is not { UseRaidRotation: true })
            return BadRequest(new { Error = "Choose a Rogue raid build." });

        try { return Ok(new { Valid = true, Preview = RogueSimRunner.Preview(request) }); }
        catch (ArgumentException ex) { return BadRequest(new { Error = ex.Message }); }
        catch (InvalidOperationException ex) { return BadRequest(new { Error = ex.Message }); }
    }

    [HttpPost("run")]
    public async Task<ActionResult<RogueSimResponse>> Run([FromBody] RogueSimRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null) return BadRequest(new { Error = "Rogue configuration required." });
        try { return Ok(await Task.Run(() => new RogueSimRunner().Run(request, cancellationToken), cancellationToken)); }
        catch (ArgumentException ex) { return BadRequest(new { Error = ex.Message }); }
        catch (SimulationEventLimitExceededException ex)
        { return UnprocessableEntity(new { Error = ex.Message }); }
    }
}
