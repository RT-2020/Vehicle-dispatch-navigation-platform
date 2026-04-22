using NetTopologySuite.Geometries;

namespace MiningNav.Api.Models;

public class DispatchTask
{
    public int Id { get; set; }
    public int VehicleId { get; set; }
    public Vehicle? Vehicle { get; set; }
    public int DestinationNodeId { get; set; }
    public RoadNode? DestinationNode { get; set; }
    public LineString? RouteGeom { get; set; }
    public double? RouteDistance { get; set; }
    public double? RouteDuration { get; set; }
    public int[]? RouteNodeIds { get; set; }
    public int[]? RouteEdgeIds { get; set; }
    public string Status { get; set; } = "assigned";
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public string CreatedBy { get; set; } = "dispatcher";
}
