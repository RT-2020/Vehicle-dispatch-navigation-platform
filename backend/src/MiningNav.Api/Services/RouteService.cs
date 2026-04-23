using MiningNav.Api.Data;
using MiningNav.Api.Models;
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

        // 获取节点坐标
        var nodes = await _db.RoadNodes
            .Where(n => nodeIds.Contains(n.Id))
            .ToDictionaryAsync(n => n.Id, n => n.Geom);

        // 获取边几何，用于在节点间插入额外的细节点
        var edges = edgeIds.Count > 0
            ? await _db.RoadEdges.Where(e => edgeIds.Contains(e.Id) && e.Geom != null)
                .ToDictionaryAsync(e => e.Id)
            : new Dictionary<int, RoadEdge>();

        // 构建折线：以节点坐标为基础，在有多点边几何的路段插入中间点
        var polyline = new List<double[]>();
        for (int i = 0; i < nodeIds.Count; i++)
        {
            // 尝试在当前节点和前一个节点之间插入边几何的中间点
            if (i > 0 && i < segments.Count)
            {
                var seg = segments[i];
                if (seg.Edge != -1 && edges.TryGetValue(seg.Edge, out var edge) && edge.Geom != null && edge.Geom.NumPoints > 2)
                {
                    var prevNodeId = nodeIds[i - 1];
                    bool forward = edge.Source == prevNodeId;
                    var edgeCoords = ExtractEdgeCoordinates(edge.Geom, forward);
                    // 只插入中间点（跳过首尾，它们对应前后节点坐标）
                    for (int j = 1; j < edgeCoords.Count - 1; j++)
                        polyline.Add(edgeCoords[j]);
                }
            }

            // 始终添加节点坐标，确保每个节点都有对应的折线点
            if (nodes.TryGetValue(nodeIds[i], out var geom) && geom != null)
            {
                polyline.Add([geom.Y, geom.X, double.IsNaN(geom.Z) ? 0 : geom.Z]);
            }
        }

        return new RouteResultDto
        {
            Polyline = polyline,
            Distance = CalculateDistanceInMeters(polyline),
            Duration = CalculateDistanceInMeters(polyline) / 8.33,
            NodeIds = nodeIds,
            EdgeIds = edgeIds
        };
    }

    private static List<double[]> ExtractEdgeCoordinates(LineString geom, bool forward)
    {
        var coords = new List<double[]>();
        int count = geom.NumPoints;
        if (forward)
        {
            for (int i = 0; i < count; i++)
            {
                var p = geom.GetCoordinateN(i);
                coords.Add([p.Y, p.X, double.IsNaN(p.Z) ? 0 : p.Z]);
            }
        }
        else
        {
            for (int i = count - 1; i >= 0; i--)
            {
                var p = geom.GetCoordinateN(i);
                coords.Add([p.Y, p.X, double.IsNaN(p.Z) ? 0 : p.Z]);
            }
        }
        return coords;
    }

    private static double CalculateDistanceInMeters(List<double[]> polyline)
    {
        double total = 0;
        for (int i = 1; i < polyline.Count; i++)
        {
            total += HaversineDistance(polyline[i - 1][0], polyline[i - 1][1], polyline[i][0], polyline[i][1]);
        }
        return total;
    }

    private static double HaversineDistance(double lat1, double lng1, double lat2, double lng2)
    {
        const double R = 6371000;
        var dLat = (lat2 - lat1) * Math.PI / 180;
        var dLng = (lng2 - lng1) * Math.PI / 180;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1 * Math.PI / 180) * Math.Cos(lat2 * Math.PI / 180) *
                Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        return R * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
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
