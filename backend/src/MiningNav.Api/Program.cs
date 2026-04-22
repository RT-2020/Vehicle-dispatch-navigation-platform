using Microsoft.EntityFrameworkCore;
using MiningNav.Api.Data;
using MiningNav.Api.Hubs;
using MiningNav.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// EF Core + PostgreSQL + NetTopologySuite
builder.Services.AddDbContext<MiningNavDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        npgsqlOptions => npgsqlOptions.UseNetTopologySuite()));

// SignalR
builder.Services.AddSignalR();

// Controllers
builder.Services.AddControllers();

// CORS — 允许 Vue dev server
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins("http://localhost:5173", "http://localhost:5174", "http://localhost:3000")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// 注册服务
builder.Services.AddScoped<IVehicleService, VehicleService>();
builder.Services.AddScoped<IRoadService, RoadService>();
builder.Services.AddScoped<IRouteService, RouteService>();
builder.Services.AddScoped<IDispatchService, DispatchService>();
builder.Services.AddScoped<IAlertService, AlertService>();

// 内置车辆模拟器（替代外部 Python 模拟器 + MQTT）
builder.Services.AddHostedService<VehicleSimulatorService>();

// MQTT 后台服务（如需接入真实车辆，取消下方注释并注释掉内置模拟器）
// builder.Services.AddSingleton<IMqttService, MqttService>();
// builder.Services.AddHostedService(sp => (MqttService)sp.GetRequiredService<IMqttService>());

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.MapControllers();
app.MapHub<MonitorHub>("/hubs/monitor");

app.Run();
