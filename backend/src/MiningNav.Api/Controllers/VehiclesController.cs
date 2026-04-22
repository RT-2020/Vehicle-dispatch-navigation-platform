using Microsoft.AspNetCore.Mvc;
using MiningNav.Api.Models.Dtos;
using MiningNav.Api.Services;

namespace MiningNav.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class VehiclesController(IVehicleService vehicleService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<VehicleDto>>> GetAll()
    {
        var vehicles = await vehicleService.GetAllAsync();
        return Ok(vehicles.Select(v => new VehicleDto
        {
            Id = v.Id, PlateNumber = v.PlateNumber, VehicleType = v.VehicleType,
            LoadStatus = v.LoadStatus, CurrentLat = v.CurrentLat, CurrentLng = v.CurrentLng,
            CurrentElevation = v.CurrentElevation, CurrentSpeed = v.CurrentSpeed, CurrentHeading = v.CurrentHeading,
            Status = v.Status, LastPositionTime = v.LastPositionTime
        }));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<VehicleDto>> GetById(int id)
    {
        var v = await vehicleService.GetByIdAsync(id);
        if (v == null) return NotFound();
        return Ok(new VehicleDto
        {
            Id = v.Id, PlateNumber = v.PlateNumber, VehicleType = v.VehicleType,
            LoadStatus = v.LoadStatus, CurrentLat = v.CurrentLat, CurrentLng = v.CurrentLng,
            CurrentSpeed = v.CurrentSpeed, CurrentHeading = v.CurrentHeading,
            Status = v.Status, LastPositionTime = v.LastPositionTime
        });
    }

    [HttpPut("{id}/load-status")]
    public async Task<IActionResult> UpdateLoadStatus(int id, [FromBody] UpdateLoadStatusRequest req)
    {
        await vehicleService.UpdateLoadStatusAsync(id, req.LoadStatus);
        return Ok(new { success = true });
    }
}
