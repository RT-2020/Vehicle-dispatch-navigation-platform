namespace MiningNav.Api.Models.Dtos;

public class VehicleDto
{
    public int Id { get; set; }
    public string PlateNumber { get; set; } = "";
    public string VehicleType { get; set; } = "";
    public string LoadStatus { get; set; } = "empty";
    public double? CurrentLat { get; set; }
    public double? CurrentLng { get; set; }
    public double CurrentElevation { get; set; }
    public double CurrentSpeed { get; set; }
    public double CurrentHeading { get; set; }
    public string Status { get; set; } = "offline";
    public DateTime? LastPositionTime { get; set; }
}

public class UpdateLoadStatusRequest
{
    public string LoadStatus { get; set; } = "empty";
}

public class RoadEdgeDto
{
    public int Id { get; set; }
    public int Source { get; set; }
    public int Target { get; set; }
    public string? RoadName { get; set; }
    public string RoadType { get; set; } = "main_haul";
    public double CostEmpty { get; set; }
    public double CostLoaded { get; set; }
    public double ReverseCostEmpty { get; set; }
    public double ReverseCostLoaded { get; set; }
    public double? MaxWeight { get; set; }
    public string Status { get; set; } = "open";
    public string? GeomGeoJson { get; set; }
}

public class CreateRoadRequest
{
    public int Source { get; set; }
    public int Target { get; set; }
    public string? RoadName { get; set; }
    public string RoadType { get; set; } = "main_haul";
    public double CostEmpty { get; set; }
    public double CostLoaded { get; set; }
    public double ReverseCostEmpty { get; set; } = -1;
    public double ReverseCostLoaded { get; set; } = -1;
    public double? MaxWeight { get; set; }
    public string? GeomGeoJson { get; set; }
}

public class UpdateRoadRequest
{
    public string? Status { get; set; }
    public double? CostEmpty { get; set; }
    public double? CostLoaded { get; set; }
    public double? ReverseCostEmpty { get; set; }
    public double? ReverseCostLoaded { get; set; }
    public double? MaxWeight { get; set; }
    public string? RoadName { get; set; }
}

public class RouteCalculateRequest
{
    public int VehicleId { get; set; }
    public int DestinationNodeId { get; set; }
    public string LoadStatus { get; set; } = "empty";
}

public class RouteResultDto
{
    public List<double[]> Polyline { get; set; } = [];
    public double Distance { get; set; }
    public double Duration { get; set; }
    public List<int> NodeIds { get; set; } = [];
    public List<int> EdgeIds { get; set; } = [];
}

public class DispatchCreateRequest
{
    public int VehicleId { get; set; }
    public int DestinationNodeId { get; set; }
}

public class DispatchTaskDto
{
    public int Id { get; set; }
    public int VehicleId { get; set; }
    public string? VehiclePlate { get; set; }
    public int DestinationNodeId { get; set; }
    public string? DestinationName { get; set; }
    public double? RouteDistance { get; set; }
    public double? RouteDuration { get; set; }
    public string Status { get; set; } = "assigned";
    public DateTime AssignedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public class UpdateDispatchStatusRequest
{
    public string Status { get; set; } = "completed";
}

public class DeviationAlertDto
{
    public int Id { get; set; }
    public int VehicleId { get; set; }
    public string? VehiclePlate { get; set; }
    public int? DispatchTaskId { get; set; }
    public double DeviationDistance { get; set; }
    public double Threshold { get; set; }
    public double? Lat { get; set; }
    public double? Lng { get; set; }
    public bool IsResolved { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class RoadNodeDto
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public string NodeType { get; set; } = "junction";
    public double? Lat { get; set; }
    public double? Lng { get; set; }
    public double? Elevation { get; set; }
}

public class VehiclePositionHistoryDto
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
}
