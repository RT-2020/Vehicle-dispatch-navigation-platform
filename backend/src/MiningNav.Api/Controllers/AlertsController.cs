using Microsoft.AspNetCore.Mvc;
using MiningNav.Api.Models.Dtos;
using MiningNav.Api.Services;

namespace MiningNav.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AlertsController(IAlertService alertService, IVehicleService vehicleService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<DeviationAlertDto>>> GetAll([FromQuery] bool? isResolved)
    {
        var alerts = await alertService.GetAllAsync(isResolved);
        var result = new List<DeviationAlertDto>();
        foreach (var a in alerts)
        {
            var v = await vehicleService.GetByIdAsync(a.VehicleId);
            result.Add(new DeviationAlertDto
            {
                Id = a.Id, VehicleId = a.VehicleId, VehiclePlate = v?.PlateNumber,
                DispatchTaskId = a.DispatchTaskId, DeviationDistance = a.DeviationDistance,
                Threshold = a.Threshold, Lat = a.Lat, Lng = a.Lng,
                IsResolved = a.IsResolved, CreatedAt = a.CreatedAt
            });
        }
        return Ok(result);
    }
}
