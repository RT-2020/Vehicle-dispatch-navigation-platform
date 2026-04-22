using Microsoft.EntityFrameworkCore;
using MiningNav.Api.Models;
using System.Text.RegularExpressions;

namespace MiningNav.Api.Data;

public class MiningNavDbContext : DbContext
{
    public MiningNavDbContext(DbContextOptions<MiningNavDbContext> options) : base(options) { }

    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<RoadNode> RoadNodes => Set<RoadNode>();
    public DbSet<RoadEdge> RoadEdges => Set<RoadEdge>();
    public DbSet<DispatchTask> DispatchTasks => Set<DispatchTask>();
    public DbSet<VehiclePositionHistory> VehiclePositionHistories => Set<VehiclePositionHistory>();
    public DbSet<DeviationAlert> DeviationAlerts => Set<DeviationAlert>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // 自动将所有表名和列名转换为 snake_case
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            entity.SetTableName(ToSnakeCase(entity.GetTableName()!));

            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(ToSnakeCase(property.GetColumnName()));
            }
        }

        modelBuilder.Entity<RoadNode>(entity =>
        {
            entity.Property(n => n.Geom).HasColumnType("geometry(PointZ, 4326)");
        });

        modelBuilder.Entity<RoadEdge>(entity =>
        {
            entity.Property(e => e.Geom).HasColumnType("geometry(LineStringZ, 4326)");
        });

        modelBuilder.Entity<DispatchTask>(entity =>
        {
            entity.Property(d => d.RouteGeom).HasColumnType("geometry(LineStringZ, 4326)");
            entity.Property(d => d.RouteNodeIds).HasColumnType("integer[]");
            entity.Property(d => d.RouteEdgeIds).HasColumnType("integer[]");
        });

        // SQL DDL 中表名是单数 vehicle_position_history，需显式映射
        modelBuilder.Entity<VehiclePositionHistory>(entity =>
        {
            entity.ToTable("vehicle_position_history");
        });
    }

    private static string ToSnakeCase(string name) =>
        Regex.Replace(name, @"([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant();
}
