namespace MiningNav.Api.Models;

public class VehiclePositionHistory
{
    public long Id { get; set; }
    public int VehicleId { get; set; }
    public double Lat { get; set; }
    public double Lng { get; set; }
    public double? Elevation { get; set; }
    public double? Speed { get; set; }
    public double? Heading { get; set; }
    public int Seq { get; set; }
    public DateTime RecordedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
