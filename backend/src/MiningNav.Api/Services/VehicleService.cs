using MiningNav.Api.Data;
using MiningNav.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace MiningNav.Api.Services;

public interface IVehicleService
{
    Task<List<Vehicle>> GetAllAsync();
    Task<Vehicle?> GetByIdAsync(int id);
    Task UpdateLoadStatusAsync(int id, string loadStatus);
    Task UpdatePositionAsync(int vehicleId, double lat, double lng, double speed, double heading, int seq, double elevation = 0);
    Task<List<VehiclePositionHistory>> GetHistoryAsync(int vehicleId, DateTime? from, DateTime? to);
}

public class VehicleService : IVehicleService
{
    private readonly MiningNavDbContext _db;
    public VehicleService(MiningNavDbContext db) => _db = db;

    public async Task<List<Vehicle>> GetAllAsync() =>
        await _db.Vehicles.OrderBy(v => v.Id).ToListAsync();

    public async Task<Vehicle?> GetByIdAsync(int id) =>
        await _db.Vehicles.FindAsync(id);

    public async Task UpdateLoadStatusAsync(int id, string loadStatus)
    {
        var v = await _db.Vehicles.FindAsync(id);
        if (v == null) return;
        v.LoadStatus = loadStatus;
        v.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }

    public async Task UpdatePositionAsync(int vehicleId, double lat, double lng, double speed, double heading, int seq, double elevation = 0)
    {
        var v = await _db.Vehicles.FindAsync(vehicleId);
        if (v == null) return;

        v.CurrentLat = lat;
        v.CurrentLng = lng;
        v.CurrentElevation = elevation;
        v.CurrentSpeed = speed;
        v.CurrentHeading = heading;
        v.LastPositionTime = DateTime.UtcNow;
        v.Status = "online";
        v.UpdatedAt = DateTime.UtcNow;

        _db.VehiclePositionHistories.Add(new VehiclePositionHistory
        {
            VehicleId = vehicleId,
            Lat = lat,
            Lng = lng,
            Elevation = elevation,
            Speed = speed,
            Heading = heading,
            Seq = seq,
            RecordedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
    }

    public async Task<List<VehiclePositionHistory>> GetHistoryAsync(int vehicleId, DateTime? from, DateTime? to)
    {
        var query = _db.VehiclePositionHistories
            .Where(h => h.VehicleId == vehicleId);

        if (from.HasValue)
            query = query.Where(h => h.RecordedAt >= from.Value);
        if (to.HasValue)
            query = query.Where(h => h.RecordedAt <= to.Value);

        return await query.OrderBy(h => h.RecordedAt).ToListAsync();
    }
}
