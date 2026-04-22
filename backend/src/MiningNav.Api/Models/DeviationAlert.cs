namespace MiningNav.Api.Models;

public class DeviationAlert
{
    public int Id { get; set; }
    public int VehicleId { get; set; }
    public Vehicle? Vehicle { get; set; }
    public int? DispatchTaskId { get; set; }
    public DispatchTask? DispatchTask { get; set; }
    public double DeviationDistance { get; set; }
    public double Threshold { get; set; } = 20.0;
    public double? Lat { get; set; }
    public double? Lng { get; set; }
    public bool IsResolved { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
