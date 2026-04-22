namespace MiningNav.Api.Models;

public class Vehicle
{
    public int Id { get; set; }
    public string PlateNumber { get; set; } = "";
    public string VehicleType { get; set; } = "dump_truck";
    public string LoadStatus { get; set; } = "empty";
    public double? CurrentLat { get; set; }
    public double? CurrentLng { get; set; }
    public double CurrentElevation { get; set; }
    public double CurrentSpeed { get; set; }
    public double CurrentHeading { get; set; }
    public DateTime? LastPositionTime { get; set; }
    public string Status { get; set; } = "offline";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
