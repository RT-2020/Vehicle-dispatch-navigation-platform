using NetTopologySuite.Geometries;

namespace MiningNav.Api.Models;

public class RoadEdge
{
    public int Id { get; set; }
    public int Source { get; set; }
    public int Target { get; set; }
    public string? RoadName { get; set; }
    public string RoadType { get; set; } = "main_haul";
    public double CostEmpty { get; set; }
    public double CostLoaded { get; set; }
    public double ReverseCostEmpty { get; set; } = -1;
    public double ReverseCostLoaded { get; set; } = -1;
    public double? MaxWeight { get; set; }
    public string Status { get; set; } = "open";
    public LineString? Geom { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
