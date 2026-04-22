using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using MiningNav.Api.Hubs;
using MiningNav.Api.Models.Dtos;
using MiningNav.Api.Services;

namespace MiningNav.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DispatchController(
    IDispatchService dispatchService,
    IRouteService routeService,
    IVehicleService vehicleService,
    IHubContext<MonitorHub> hub) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<DispatchTaskDto>>> GetAll([FromQuery] string? status)
    {
        var tasks = await dispatchService.GetAllAsync(status);
        var result = new List<DispatchTaskDto>();
        foreach (var t in tasks)
        {
            var v = await vehicleService.GetByIdAsync(t.VehicleId);
            var destName = await dispatchService.GetNodeNameAsync(t.DestinationNodeId);
            result.Add(new DispatchTaskDto
            {
                Id = t.Id, VehicleId = t.VehicleId, VehiclePlate = v?.PlateNumber,
                DestinationNodeId = t.DestinationNodeId, DestinationName = destName,
                RouteDistance = t.RouteDistance, RouteDuration = t.RouteDuration,
                Status = t.Status, AssignedAt = t.AssignedAt, CompletedAt = t.CompletedAt
            });
        }
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<DispatchTaskDto>> Create([FromBody] DispatchCreateRequest req)
    {
        // 1. 计算路线
        var vehicle = await vehicleService.GetByIdAsync(req.VehicleId);
        if (vehicle == null) return NotFound(new { message = "车辆不存在" });

        var route = await routeService.CalculateRouteAsync(req.VehicleId, req.DestinationNodeId, vehicle.LoadStatus);
        if (route == null) return BadRequest(new { message = "路线计算失败" });

        // 2. 创建调度任务
        var task = await dispatchService.CreateAsync(
            req.VehicleId, req.DestinationNodeId,
            route.NodeIds.ToArray(), route.EdgeIds.ToArray(),
            route.Distance, route.Duration, route.Polyline);

        // 3. 推送通知
        await hub.Clients.All.SendAsync("DispatchCreated", new
        {
            id = task.Id,
            vehicleId = req.VehicleId,
            destinationNodeId = req.DestinationNodeId,
            route = route,
            status = "assigned"
        });

        return Ok(new DispatchTaskDto
        {
            Id = task.Id, VehicleId = task.VehicleId, VehiclePlate = vehicle.PlateNumber,
            DestinationNodeId = task.DestinationNodeId,
            DestinationName = await dispatchService.GetNodeNameAsync(req.DestinationNodeId),
            RouteDistance = route.Distance, RouteDuration = route.Duration,
            Status = task.Status, AssignedAt = task.AssignedAt
        });
    }

    [HttpPut("{id}/status")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateDispatchStatusRequest req)
    {
        await dispatchService.UpdateStatusAsync(id, req.Status);
        await hub.Clients.All.SendAsync("DispatchStatusChanged", new { id, status = req.Status });
        return Ok(new { success = true });
    }
}
