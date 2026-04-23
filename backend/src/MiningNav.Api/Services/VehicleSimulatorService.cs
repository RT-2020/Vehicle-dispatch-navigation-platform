using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using MiningNav.Api.Data;
using MiningNav.Api.Hubs;
using MiningNav.Api.Models;
using NetTopologySuite.Geometries;

namespace MiningNav.Api.Services;

/// <summary>
/// 内置车辆模拟器 — 替代外部 Python 模拟器
/// 作为 BackgroundService 运行，模拟矿卡在路网上行驶，
/// 并通过 SignalR 直接推送位置和状态更新到前端。
/// </summary>
public class VehicleSimulatorService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubContext<MonitorHub> _hub;
    private readonly ILogger<VehicleSimulatorService> _log;

    // 节点坐标缓存 (nodeId → waypoint)
    private readonly Dictionary<int, Waypoint> _nodeCoords = new();

    // 边几何缓存 ((source, target) → 中间路径点列表)
    private readonly Dictionary<(int, int), List<Waypoint>> _edgePaths = new();

    // 车辆模拟状态
    private readonly Dictionary<int, SimVehicle> _vehicles = new();

    // 默认路线 (与 Python 模拟器和数据库 seed data 一致)
    private static readonly Dictionary<string, int[]> DefaultRouteNodeIds = new()
    {
        ["west"] = [1, 4, 7, 10, 13, 14],
        ["center"] = [1, 2, 5, 8, 11, 14, 13],
        ["east"] = [3, 6, 9, 12, 15, 14],
    };

    private static readonly string[] RouteKeys = ["west", "center", "east"];
    private DateTime _lastStatusPush = DateTime.MinValue;

    private record Waypoint(double Lat, double Lng, double Elev);

    private class SimVehicle
    {
        public int VehicleId;
        public double Lat, Lng, Heading, Speed, Elev;
        public List<Waypoint> DefaultRoute = [];
        public int DefaultIndex;
        public bool GoingForward = true;
        public string LoadStatus = "empty";
        public double BaseSpeed;
        public int Seq;

        // 派发任务状态
        public int? DispatchId;
        public List<Waypoint>? DispatchRoute;
        public int DispatchIndex;
    }

    public VehicleSimulatorService(
        IServiceScopeFactory scopeFactory,
        IHubContext<MonitorHub> hub,
        ILogger<VehicleSimulatorService> log)
    {
        _scopeFactory = scopeFactory;
        _hub = hub;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _log.LogInformation("内置车辆模拟器启动...");

        // 等待数据库就绪
        await Task.Delay(3000, stoppingToken);

        await InitializeAsync();

        _log.LogInformation("模拟器初始化完成: {Count} 辆车辆, {NodeCount} 个节点",
            _vehicles.Count, _nodeCoords.Count);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await TickAsync();
                await Task.Delay(5000, stoppingToken);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _log.LogError(ex, "模拟器更新失败，1秒后重试");
                await Task.Delay(1000, stoppingToken);
            }
        }
    }

    // ======== 初始化 ========

    private async Task InitializeAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MiningNavDbContext>();

        // 缓存所有节点坐标（含高程）
        var nodes = await db.RoadNodes.ToListAsync();
        foreach (var node in nodes)
        {
            if (node.Geom != null)
                _nodeCoords[node.Id] = new Waypoint(node.Geom.Y, node.Geom.X, double.IsNaN(node.Geom.Z) ? 0 : node.Geom.Z);
        }

        // 缓存所有边几何路径（含正反方向）
        var edges = await db.RoadEdges.Where(e => e.Geom != null).ToListAsync();
        foreach (var edge in edges)
        {
            var forward = ExtractWaypoints(edge.Geom!);
            _edgePaths[(edge.Source, edge.Target)] = forward;
            _edgePaths[(edge.Target, edge.Source)] = forward.AsEnumerable().Reverse().ToList();
        }

        // 加载车辆并分配路线
        var vehicles = await db.Vehicles.OrderBy(v => v.Id).ToListAsync();
        var random = new Random();

        for (var i = 0; i < vehicles.Count; i++)
        {
            var v = vehicles[i];
            var routeKey = RouteKeys[i % RouteKeys.Length];
            var route = BuildRoute(DefaultRouteNodeIds[routeKey]);

            var sim = new SimVehicle
            {
                VehicleId = v.Id,
                DefaultRoute = route,
                DefaultIndex = random.Next(0, Math.Max(route.Count, 1)),
                BaseSpeed = 15.0 + random.NextDouble() * 20.0,
                LoadStatus = v.LoadStatus ?? "empty",
            };

            // 使用数据库中的已有位置，否则用路线节点
            if (v.CurrentLat.HasValue && v.CurrentLng.HasValue)
            {
                sim.Lat = v.CurrentLat.Value;
                sim.Lng = v.CurrentLng.Value;
                sim.Elev = route.Count > 0 ? route[sim.DefaultIndex].Elev : 0;
            }
            else if (route.Count > 0)
            {
                sim.Lat = route[sim.DefaultIndex].Lat;
                sim.Lng = route[sim.DefaultIndex].Lng;
                sim.Elev = route[sim.DefaultIndex].Elev;
            }

            sim.Heading = v.CurrentHeading;
            sim.Speed = 0;

            _vehicles[v.Id] = sim;
        }
    }

    private List<Waypoint> BuildRoute(int[] nodeIds)
    {
        var route = new List<Waypoint>();
        for (int i = 0; i < nodeIds.Length; i++)
        {
            if (i == 0)
            {
                if (_nodeCoords.TryGetValue(nodeIds[i], out var wp))
                    route.Add(wp);
                continue;
            }

            // 优先使用边几何路径，使路线沿实际道路行驶
            if (_edgePaths.TryGetValue((nodeIds[i - 1], nodeIds[i]), out var edgePoints) && edgePoints.Count > 0)
            {
                for (int j = 1; j < edgePoints.Count; j++)
                    route.Add(edgePoints[j]);
            }
            else if (_nodeCoords.TryGetValue(nodeIds[i], out var wp))
            {
                route.Add(wp);
            }
        }
        return route;
    }

    private static List<Waypoint> ExtractWaypoints(LineString geom)
    {
        var points = new List<Waypoint>();
        for (int i = 0; i < geom.NumPoints; i++)
        {
            var p = geom.GetCoordinateN(i);
            points.Add(new Waypoint(p.Y, p.X, double.IsNaN(p.Z) ? 0 : p.Z));
        }
        return points;
    }

    // ======== 主循环 ========

    private async Task TickAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var vehicleService = scope.ServiceProvider.GetRequiredService<IVehicleService>();

        // 检查派发任务（每次 tick 都检查，保证及时响应）
        await CheckDispatchTasksAsync();

        // 更新所有车辆位置
        var moveSpeed = 0.0002; // 每个周期移动的经纬度距离
        var random = new Random();

        foreach (var sim in _vehicles.Values)
        {
            MoveVehicle(sim, moveSpeed, random);
            await PushPositionUpdate(sim, vehicleService);
        }

        // 每 30 秒推送一次状态
        if ((DateTime.UtcNow - _lastStatusPush).TotalSeconds >= 30)
        {
            await PushStatusUpdates();
            _lastStatusPush = DateTime.UtcNow;
        }
    }

    private void MoveVehicle(SimVehicle sim, double moveSpeed, Random random)
    {
        // 判断当前跟随哪条路线
        List<Waypoint> route;
        ref int index = ref sim.DefaultIndex;

        if (sim.DispatchRoute is { Count: > 0 })
        {
            route = sim.DispatchRoute;
            index = ref sim.DispatchIndex;
        }
        else
        {
            route = sim.DefaultRoute;
        }

        if (route.Count == 0) return;

        // 计算目标 waypoint
        var targetIndex = sim.DispatchRoute != null
            ? index + 1  // 派发路线：单向前进
            : (sim.GoingForward ? index + 1 : index - 1);

        if (targetIndex < 0 || targetIndex >= route.Count)
        {
            if (sim.DispatchRoute != null)
            {
                // 派发路线完成 — 稍后在 CompleteDispatchAsync 中处理
                return;
            }

            // 默认路线：反转方向，更新载重状态
            sim.GoingForward = !sim.GoingForward;
            sim.LoadStatus = sim.GoingForward ? "empty" : "loaded";
            targetIndex = sim.GoingForward ? index + 1 : index - 1;
            if (targetIndex < 0 || targetIndex >= route.Count) return;
        }

        var target = route[targetIndex];
        var dlat = target.Lat - sim.Lat;
        var dlng = target.Lng - sim.Lng;
        var dist = Math.Sqrt(dlat * dlat + dlng * dlng);

        if (dist < moveSpeed)
        {
            sim.Lat = target.Lat;
            sim.Lng = target.Lng;
            sim.Elev = target.Elev;
            index = targetIndex;
        }
        else
        {
            sim.Lat += dlat / dist * moveSpeed;
            sim.Lng += dlng / dist * moveSpeed;
            // 高程线性插值
            sim.Elev = sim.Elev + (target.Elev - sim.Elev) * (moveSpeed / dist);
        }

        sim.Speed = sim.BaseSpeed + random.NextDouble() * 4 - 2;
        sim.Heading = dist > 0.0000001
            ? Math.Atan2(dlng, dlat) * 180.0 / Math.PI
            : sim.Heading;
        if (sim.Heading < 0) sim.Heading += 360;
        sim.Seq++;
    }

    private async Task PushPositionUpdate(SimVehicle sim, IVehicleService vehicleService)
    {
        // 更新数据库
        await vehicleService.UpdatePositionAsync(
            sim.VehicleId, sim.Lat, sim.Lng, sim.Speed, sim.Heading, sim.Seq);

        // 通过 SignalR 推送
        await _hub.Clients.All.SendAsync("VehiclePositionUpdated", new
        {
            vehicleId = sim.VehicleId,
            lat = Math.Round(sim.Lat, 6),
            lng = Math.Round(sim.Lng, 6),
            elevation = Math.Round(sim.Elev, 1),
            speed = Math.Round(sim.Speed, 1),
            heading = Math.Round(sim.Heading, 1),
            timestamp = DateTime.UtcNow
        });

        // 检查派发路线是否完成
        if (sim.DispatchRoute != null && sim.DispatchIndex >= sim.DispatchRoute.Count - 1)
        {
            await CompleteDispatchAsync(sim.DispatchId!.Value);
            sim.DispatchRoute = null;
            sim.DispatchId = null;
            sim.DispatchIndex = 0;
        }
    }

    private async Task PushStatusUpdates()
    {
        foreach (var sim in _vehicles.Values)
        {
            using var scope = _scopeFactory.CreateScope();
            var vehicleService = scope.ServiceProvider.GetRequiredService<IVehicleService>();
            await vehicleService.UpdateLoadStatusAsync(sim.VehicleId, sim.LoadStatus);
        }

        await _hub.Clients.All.SendAsync("VehicleStatusUpdated", new
        {
            vehicleIds = _vehicles.Keys.ToList(),
            status = "online"
        });
    }

    // ======== 派发任务处理 ========

    private async Task CheckDispatchTasksAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MiningNavDbContext>();

        // 查找所有待执行的派发任务
        var pendingTasks = await db.DispatchTasks
            .Where(t => t.Status == "assigned")
            .OrderBy(t => t.AssignedAt)
            .ToListAsync();

        foreach (var task in pendingTasks)
        {
            if (!_vehicles.TryGetValue(task.VehicleId, out var sim)) continue;
            if (sim.DispatchId.HasValue) continue; // 已在执行派发

            // 从 RouteNodeIds 构建派发路线
            if (task.RouteNodeIds is not { Length: > 1 }) continue;

            var route = BuildRoute(task.RouteNodeIds);
            if (route.Count < 2) continue;

            sim.DispatchRoute = route;
            sim.DispatchIndex = 0;
            sim.DispatchId = task.Id;

            // 更新状态为 in_progress
            task.Status = "in_progress";
            await db.SaveChangesAsync();

            await _hub.Clients.All.SendAsync("DispatchStatusChanged", new
            {
                id = task.Id,
                status = "in_progress",
                vehicleId = task.VehicleId
            });

            _log.LogInformation("车辆 {VehicleId} 开始执行派发任务 #{TaskId}（{Waypoints} 个途经点）",
                task.VehicleId, task.Id, route.Count);
        }

        // 检查是否有已取消的派发任务
        var cancelledIds = _vehicles.Values
            .Where(v => v.DispatchId.HasValue)
            .Select(v => v.DispatchId!.Value)
            .ToList();

        if (cancelledIds.Count > 0)
        {
            var cancelled = await db.DispatchTasks
                .Where(t => cancelledIds.Contains(t.Id) && t.Status == "cancelled")
                .ToListAsync();

            foreach (var task in cancelled)
            {
                if (!_vehicles.TryGetValue(task.VehicleId, out var sim)) continue;
                sim.DispatchRoute = null;
                sim.DispatchId = null;
                sim.DispatchIndex = 0;
                _log.LogInformation("车辆 {VehicleId} 的派发任务 #{TaskId} 已取消", task.VehicleId, task.Id);
            }
        }
    }

    private async Task CompleteDispatchAsync(int dispatchId)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MiningNavDbContext>();

        var task = await db.DispatchTasks.FindAsync(dispatchId);
        if (task == null) return;

        task.Status = "completed";
        task.CompletedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        await _hub.Clients.All.SendAsync("DispatchStatusChanged", new
        {
            id = task.Id,
            status = "completed",
            vehicleId = task.VehicleId
        });

        _log.LogInformation("派发任务 #{TaskId} 已完成（车辆 {VehicleId}）", task.Id, task.VehicleId);
    }
}
