using MiningNav.Api.Data;
using MiningNav.Api.Models.Dtos;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

namespace MiningNav.Api.Services;

public interface IRouteService
{
    Task<RouteResultDto?> CalculateRouteAsync(int vehicleId, int destinationNodeId, string loadStatus);
}

public class RouteService : IRouteService
{
    private readonly MiningNavDbContext _db;

    public RouteService(MiningNavDbContext db) => _db = db;

    public async Task<RouteResultDto?> CalculateRouteAsync(int vehicleId, int destinationNodeId, string loadStatus)
    {
        var vehicle = await _db.Vehicles.FindAsync(vehicleId);
        if (vehicle?.CurrentLat == null || vehicle?.CurrentLng == null)
            return null;

        // 找到距离车辆最近的节点
        var vehiclePoint = new Point(vehicle.CurrentLng.Value, vehicle.CurrentLat.Value) { SRID = 4326 };
        var nearestNode = await _db.RoadNodes
            .OrderBy(n => n.Geom!.Distance(vehiclePoint))
            .FirstOrDefaultAsync();

        if (nearestNode == null) return null;

        var startNodeId = nearestNode.Id;

        // 根据 loadStatus 选择 cost 列
        var costCol = loadStatus == "loaded" ? "cost_loaded" : "cost_empty";
        var revCostCol = loadStatus == "loaded" ? "reverse_cost_loaded" : "reverse_cost_empty";

        var sql = $@"
            SELECT seq, node, edge, cost, agg_cost
            FROM pgr_dijkstra(
                'SELECT id, source, target, {costCol} AS cost,
                        {revCostCol} AS reverse_cost
                 FROM road_edges WHERE status = ''open''',
                {startNodeId}, {destinationNodeId}, directed := true
            )";

        var segments = new List<RouteSegment>();
        var conn = _db.Database.GetDbConnection();
        await conn.OpenAsync();
        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                segments.Add(new RouteSegment
                {
                    Seq = reader.GetInt32(0),
                    Node = reader.GetInt32(1),
                    Edge = reader.GetInt32(2),
                    Cost = reader.GetDouble(3),
                    AggCost = reader.GetDouble(4)
                });
            }
        }
        finally
        {
            await conn.CloseAsync();
        }

        if (segments.Count == 0) return null;

        // 收集节点和边的 ID
        var nodeIds = segments.Select(s => s.Node).ToList();
        var edgeIds = segments.Where(s => s.Edge != -1).Select(s => s.Edge).ToList();

        // 获取节点坐标构建 polyline
        var nodes = await _db.RoadNodes
            .Where(n => nodeIds.Contains(n.Id))
            .ToDictionaryAsync(n => n.Id, n => n.Geom);

        var polyline = new List<double[]>();
        foreach (var nodeId in nodeIds)
        {
            if (nodes.TryGetValue(nodeId, out var geom) && geom != null)
            {
                polyline.Add([geom.Y, geom.X, double.IsNaN(geom.Z) ? 0 : geom.Z]); // [lat, lng, elevation]
            }
        }

        return new RouteResultDto
        {
            Polyline = polyline,
            Distance = segments.LastOrDefault()?.AggCost ?? 0,
            Duration = segments.LastOrDefault()?.AggCost ?? 0,
            NodeIds = nodeIds,
            EdgeIds = edgeIds
        };
    }

    private class RouteSegment
    {
        public int Seq { get; set; }
        public int Node { get; set; }
        public int Edge { get; set; }
        public double Cost { get; set; }
        public double AggCost { get; set; }
    }
}
