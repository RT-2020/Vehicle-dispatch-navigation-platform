using MiningNav.Api.Data;
using MiningNav.Api.Models;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

namespace MiningNav.Api.Services;

public interface IDispatchService
{
    Task<DispatchTask> CreateAsync(int vehicleId, int destinationNodeId, int[] routeNodeIds, int[] routeEdgeIds, double distance, double duration, List<double[]> polyline);
    Task<List<DispatchTask>> GetAllAsync(string? status);
    Task UpdateStatusAsync(int id, string status);
    Task<DispatchTask?> GetByIdAsync(int id);
    Task<string?> GetNodeNameAsync(int nodeId);
}

public class DispatchService : IDispatchService
{
    private readonly MiningNavDbContext _db;
    public DispatchService(MiningNavDbContext db) => _db = db;

    public async Task<DispatchTask> CreateAsync(int vehicleId, int destinationNodeId, int[] routeNodeIds, int[] routeEdgeIds, double distance, double duration, List<double[]> polyline)
    {
        // 构建路线几何（3D，含高程）
        var coords = polyline.Select(p => new CoordinateZ(p[1], p[0], p.Length > 2 ? p[2] : 0)).ToArray();
        var geom = coords.Length >= 2 ? new LineString(coords) { SRID = 4326 } : null;

        var task = new DispatchTask
        {
            VehicleId = vehicleId,
            DestinationNodeId = destinationNodeId,
            RouteNodeIds = routeNodeIds,
            RouteEdgeIds = routeEdgeIds,
            RouteDistance = distance,
            RouteDuration = duration,
            RouteGeom = geom,
            Status = "assigned"
        };

        _db.DispatchTasks.Add(task);
        await _db.SaveChangesAsync();
        return task;
    }

    public async Task<List<DispatchTask>> GetAllAsync(string? status)
    {
        var q = _db.DispatchTasks.AsQueryable();
        if (!string.IsNullOrEmpty(status))
            q = q.Where(t => t.Status == status);
        return await q.OrderByDescending(t => t.AssignedAt).ToListAsync();
    }

    public async Task UpdateStatusAsync(int id, string status)
    {
        var t = await _db.DispatchTasks.FindAsync(id);
        if (t == null) return;
        t.Status = status;
        if (status == "completed" || status == "cancelled")
            t.CompletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }

    public async Task<DispatchTask?> GetByIdAsync(int id) =>
        await _db.DispatchTasks.FindAsync(id);

    public async Task<string?> GetNodeNameAsync(int nodeId)
    {
        var node = await _db.RoadNodes.FindAsync(nodeId);
        return node?.Name;
    }
}
