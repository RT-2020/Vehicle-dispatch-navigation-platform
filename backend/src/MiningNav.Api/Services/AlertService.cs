using MiningNav.Api.Data;
using MiningNav.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace MiningNav.Api.Services;

public interface IAlertService
{
    Task<List<DeviationAlert>> GetAllAsync(bool? isResolved);
    Task CreateAlertAsync(int vehicleId, int? dispatchTaskId, double distance, double threshold, double lat, double lng);
}

public class AlertService : IAlertService
{
    private readonly MiningNavDbContext _db;
    public AlertService(MiningNavDbContext db) => _db = db;

    public async Task<List<DeviationAlert>> GetAllAsync(bool? isResolved)
    {
        var q = _db.DeviationAlerts.AsQueryable();
        if (isResolved.HasValue)
            q = q.Where(a => a.IsResolved == isResolved.Value);
        return await q.OrderByDescending(a => a.CreatedAt).Take(100).ToListAsync();
    }

    public async Task CreateAlertAsync(int vehicleId, int? dispatchTaskId, double distance, double threshold, double lat, double lng)
    {
        _db.DeviationAlerts.Add(new DeviationAlert
        {
            VehicleId = vehicleId,
            DispatchTaskId = dispatchTaskId,
            DeviationDistance = distance,
            Threshold = threshold,
            Lat = lat,
            Lng = lng
        });
        await _db.SaveChangesAsync();
    }
}
