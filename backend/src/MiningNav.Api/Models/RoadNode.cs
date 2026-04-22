using NetTopologySuite.Geometries;

namespace MiningNav.Api.Models;

public class RoadNode
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public string NodeType { get; set; } = "junction";
    public double? Elevation { get; set; }
    public Point? Geom { get; set; }
}
