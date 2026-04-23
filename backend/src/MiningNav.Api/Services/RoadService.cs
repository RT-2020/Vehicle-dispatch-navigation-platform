using MiningNav.Api.Data;
using MiningNav.Api.Models;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.IO;
using System.Text.Json;

namespace MiningNav.Api.Services;

public interface IRoadService
{
    Task<List<RoadEdge>> GetAllAsync();
    Task<List<RoadNode>> GetAllNodesAsync();
    Task<RoadEdge?> GetByIdAsync(int id);
    Task<RoadEdge> CreateAsync(double sourceLat, double sourceLng, double targetLat, double targetLng, string? roadName, string roadType, double costEmpty, double costLoaded, double revCostEmpty, double revCostLoaded, double? maxWeight, double? sourceElev = null, double? targetElev = null);
    Task UpdateAsync(int id, string? status, double? costEmpty, double? costLoaded, double? revCostEmpty, double? revCostLoaded, double? maxWeight, string? roadName);
    Task DeleteAsync(int id);
    Task RebuildTopologyAsync();
}

public class RoadService : IRoadService
{
    private readonly MiningNavDbContext _db;
    public RoadService(MiningNavDbContext db) => _db = db;

    public async Task<List<RoadEdge>> GetAllAsync() =>
        await _db.RoadEdges.OrderBy(e => e.Id).ToListAsync();

    public async Task<List<RoadNode>> GetAllNodesAsync() =>
        await _db.RoadNodes.OrderBy(n => n.Id).ToListAsync();

    public async Task<RoadEdge?> GetByIdAsync(int id) =>
        await _db.RoadEdges.FindAsync(id);

    public async Task<RoadEdge> CreateAsync(double sourceLat, double sourceLng, double targetLat, double targetLng, string? roadName, string roadType, double costEmpty, double costLoaded, double revCostEmpty, double revCostLoaded, double? maxWeight, double? sourceElev = null, double? targetElev = null)
    {
        var coords = sourceElev.HasValue && targetElev.HasValue
            ? new NetTopologySuite.Geometries.Coordinate[] {
                new NetTopologySuite.Geometries.CoordinateZ(sourceLng, sourceLat, sourceElev.Value),
                new NetTopologySuite.Geometries.CoordinateZ(targetLng, targetLat, targetElev.Value)
              }
            : new NetTopologySuite.Geometries.Coordinate[] {
                new NetTopologySuite.Geometries.CoordinateZ(sourceLng, sourceLat, sourceElev ?? 0),
                new NetTopologySuite.Geometries.CoordinateZ(targetLng, targetLat, targetElev ?? 0)
              };

        var geom = new NetTopologySuite.Geometries.LineString(coords)
        { SRID = 4326 };

        var edge = new RoadEdge
        {
            Source = 0, Target = 0,
            RoadName = roadName,
            RoadType = roadType,
            CostEmpty = costEmpty,
            CostLoaded = costLoaded,
            ReverseCostEmpty = revCostEmpty,
            ReverseCostLoaded = revCostLoaded,
            MaxWeight = maxWeight,
            Geom = geom
        };

        _db.RoadEdges.Add(edge);
        await _db.SaveChangesAsync();
        return edge;
    }

    public async Task UpdateAsync(int id, string? status, double? costEmpty, double? costLoaded, double? revCostEmpty, double? revCostLoaded, double? maxWeight, string? roadName)
    {
        var e = await _db.RoadEdges.FindAsync(id);
        if (e == null) return;
        if (status != null) e.Status = status;
        if (costEmpty.HasValue) e.CostEmpty = costEmpty.Value;
        if (costLoaded.HasValue) e.CostLoaded = costLoaded.Value;
        if (revCostEmpty.HasValue) e.ReverseCostEmpty = revCostEmpty.Value;
        if (revCostLoaded.HasValue) e.ReverseCostLoaded = revCostLoaded.Value;
        if (maxWeight.HasValue) e.MaxWeight = maxWeight;
        if (roadName != null) e.RoadName = roadName;
        e.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var e = await _db.RoadEdges.FindAsync(id);
        if (e == null) return;
        _db.RoadEdges.Remove(e);
        await _db.SaveChangesAsync();
    }

    public async Task RebuildTopologyAsync()
    {
        await _db.Database.ExecuteSqlRawAsync("SELECT pgr_createTopology('road_edges', 0.0001, 'geom', 'id', 'source', 'target')");
    }
}
