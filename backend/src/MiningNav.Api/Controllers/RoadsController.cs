using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using MiningNav.Api.Hubs;
using MiningNav.Api.Models.Dtos;
using MiningNav.Api.Services;
using NetTopologySuite.IO;
using System.Text;
using System.Text.Json;

namespace MiningNav.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RoadsController(IRoadService roadService, IHubContext<MonitorHub> hub) : ControllerBase
{
    private static readonly GeoJsonReader _geoReader = new();

    [HttpGet]
    public async Task<ActionResult<List<RoadEdgeDto>>> GetAll()
    {
        var edges = await roadService.GetAllAsync();
        return Ok(edges.Select(e => new RoadEdgeDto
        {
            Id = e.Id, Source = e.Source, Target = e.Target,
            RoadName = e.RoadName, RoadType = e.RoadType,
            CostEmpty = e.CostEmpty, CostLoaded = e.CostLoaded,
            ReverseCostEmpty = e.ReverseCostEmpty, ReverseCostLoaded = e.ReverseCostLoaded,
            MaxWeight = e.MaxWeight, Status = e.Status,
            GeomGeoJson = e.Geom != null ? ToGeoJson(e.Geom) : null
        }));
    }

    [HttpGet("nodes")]
    public async Task<ActionResult<List<RoadNodeDto>>> GetAllNodes()
    {
        var nodes = await roadService.GetAllNodesAsync();
        return Ok(nodes.Select(n => new RoadNodeDto
        {
            Id = n.Id, Name = n.Name, NodeType = n.NodeType, Elevation = n.Elevation,
            Lat = n.Geom?.Y, Lng = n.Geom?.X
        }));
    }

    [HttpPost]
    public async Task<ActionResult<RoadEdgeDto>> Create([FromBody] CreateRoadRequest req)
    {
        // 解析 GeoJSON 获取起终点坐标，如果没有则用 source/target 查找节点
        double sourceLat = 0, sourceLng = 0, targetLat = 0, targetLng = 0;
        double? sourceElev = null, targetElev = null;
        if (!string.IsNullOrEmpty(req.GeomGeoJson))
        {
            var geom = _geoReader.Read<NetTopologySuite.Geometries.Geometry>(req.GeomGeoJson);
            if (geom.Coordinates.Length >= 2)
            {
                sourceLng = geom.Coordinates[0].X;
                sourceLat = geom.Coordinates[0].Y;
                targetLng = geom.Coordinates[1].X;
                targetLat = geom.Coordinates[1].Y;
                sourceElev = double.IsNaN(geom.Coordinates[0].Z) ? null : geom.Coordinates[0].Z;
                targetElev = double.IsNaN(geom.Coordinates[1].Z) ? null : geom.Coordinates[1].Z;
            }
        }

        var edge = await roadService.CreateAsync(
            sourceLat, sourceLng, targetLat, targetLng,
            req.RoadName, req.RoadType,
            req.CostEmpty, req.CostLoaded,
            req.ReverseCostEmpty, req.ReverseCostLoaded, req.MaxWeight,
            sourceElev, targetElev);

        await hub.Clients.All.SendAsync("RoadUpdated", new { roadId = edge.Id, action = "created" });
        return CreatedAtAction(nameof(GetAll), new { id = edge.Id }, edge);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateRoadRequest req)
    {
        await roadService.UpdateAsync(id, req.Status, req.CostEmpty, req.CostLoaded,
            req.ReverseCostEmpty, req.ReverseCostLoaded, req.MaxWeight, req.RoadName);
        await hub.Clients.All.SendAsync("RoadUpdated", new { roadId = id, action = "updated" });
        return Ok(new { success = true });
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        await roadService.DeleteAsync(id);
        await hub.Clients.All.SendAsync("RoadUpdated", new { roadId = id, action = "deleted" });
        return Ok(new { success = true });
    }

    [HttpPost("rebuild-topology")]
    public async Task<IActionResult> RebuildTopology()
    {
        await roadService.RebuildTopologyAsync();
        return Ok(new { success = true, message = "路网拓扑已重建" });
    }

    /// <summary>
    /// 手动序列化几何为 GeoJSON，确保保留 Z 高程坐标
    /// </summary>
    private static string ToGeoJson(NetTopologySuite.Geometries.Geometry geom)
    {
        if (geom is NetTopologySuite.Geometries.LineString ls)
        {
            var sb = new StringBuilder("{\"type\":\"LineString\",\"coordinates\":[");
            for (int i = 0; i < ls.Coordinates.Length; i++)
            {
                if (i > 0) sb.Append(',');
                var c = ls.Coordinates[i];
                var z = !double.IsNaN(c.Z) ? c.Z : 0;
                sb.Append($"[{c.X.ToString(System.Globalization.CultureInfo.InvariantCulture)},{c.Y.ToString(System.Globalization.CultureInfo.InvariantCulture)},{z.ToString(System.Globalization.CultureInfo.InvariantCulture)}]");
            }
            sb.Append("]}");
            return sb.ToString();
        }
        if (geom is NetTopologySuite.Geometries.Point p)
        {
            var z = !double.IsNaN(p.Z) ? p.Z : 0;
            return $"{{\"type\":\"Point\",\"coordinates\":[{p.X.ToString(System.Globalization.CultureInfo.InvariantCulture)},{p.Y.ToString(System.Globalization.CultureInfo.InvariantCulture)},{z.ToString(System.Globalization.CultureInfo.InvariantCulture)}]}}";
        }
        var writer = new GeoJsonWriter();
        return writer.Write(geom);
    }
}
