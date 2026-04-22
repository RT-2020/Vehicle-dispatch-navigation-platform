using Microsoft.AspNetCore.Mvc;
using MiningNav.Api.Models.Dtos;
using MiningNav.Api.Services;

namespace MiningNav.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RoutesController(IRouteService routeService, IDispatchService dispatchService) : ControllerBase
{
    [HttpPost("calculate")]
    public async Task<ActionResult<RouteResultDto>> Calculate([FromBody] RouteCalculateRequest req)
    {
        var result = await routeService.CalculateRouteAsync(req.VehicleId, req.DestinationNodeId, req.LoadStatus);
        if (result == null) return NotFound(new { message = "无法计算路线，请检查车辆位置或目标节点" });
        return Ok(result);
    }
}
