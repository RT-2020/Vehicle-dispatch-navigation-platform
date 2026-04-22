using Microsoft.AspNetCore.SignalR;
using MiningNav.Api.Hubs;
using MiningNav.Api.Models;
using MiningNav.Api.Services;
using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Protocol;
using System.Text;
using System.Text.Json;

namespace MiningNav.Api.Services;

public interface IMqttService
{
    Task StartAsync(CancellationToken ct);
    Task StopAsync(CancellationToken ct);
    Task PublishAsync(string topic, string payload);
}

public class MqttService : IMqttService, IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubContext<MonitorHub> _hub;
    private IMqttClient? _client;
    private readonly ILogger<MqttService> _log;

    public MqttService(IServiceScopeFactory scopeFactory, IHubContext<MonitorHub> hub, ILogger<MqttService> log)
    {
        _scopeFactory = scopeFactory;
        _hub = hub;
        _log = log;
    }

    public async Task StartAsync(CancellationToken ct)
    {
        var factory = new MqttFactory();
        _client = factory.CreateMqttClient();

        var options = new MqttClientOptionsBuilder()
            .WithTcpServer("broker.emqx.io", 1883)
            .WithClientId($"mining-nav-backend-{Guid.NewGuid():N}"[..40])
            .Build();

        _client.ApplicationMessageReceivedAsync += HandleMessageAsync;

        _client.DisconnectedAsync += async e =>
        {
            _log.LogWarning("MQTT 断开连接: {Reason}，10秒后重连...", e.Reason);
            await Task.Delay(10000, ct);
            try { await _client.ConnectAsync(options, ct); }
            catch { _log.LogError("MQTT 重连失败"); }
        };

        // 启动连接（不阻塞）
        _ = ConnectWithRetryAsync(options, ct);
        await Task.CompletedTask;
    }

    private async Task ConnectWithRetryAsync(MqttClientOptions options, CancellationToken ct)
    {
        for (int i = 0; i < 10; i++)
        {
            try
            {
                await _client!.ConnectAsync(options, ct);
                await _client.SubscribeAsync(new MqttTopicFilterBuilder().WithTopic("mining/nav/vehicle/+/position").Build());
                await _client.SubscribeAsync(new MqttTopicFilterBuilder().WithTopic("mining/nav/vehicle/+/status").Build());
                _log.LogInformation("MQTT 已连接并订阅");
                return;
            }
            catch (Exception ex)
            {
                _log.LogWarning("MQTT 连接失败 (尝试 {N}/10): {Msg}", i + 1, ex.Message);
                await Task.Delay(5000, ct);
            }
        }
        _log.LogError("MQTT 连接最终失败，位置上报功能不可用");
    }

    public async Task StopAsync(CancellationToken ct)
    {
        if (_client?.IsConnected == true)
            await _client.DisconnectAsync();
    }

    public async Task PublishAsync(string topic, string payload)
    {
        if (_client?.IsConnected != true) return;
        var msg = new MqttApplicationMessageBuilder().WithTopic(topic).WithPayload(payload).Build();
        await _client.PublishAsync(msg);
    }

    private async Task HandleMessageAsync(MqttApplicationMessageReceivedEventArgs e)
    {
        try
        {
            var payloadBytes = e.ApplicationMessage.PayloadSegment;
            if (payloadBytes.Array == null || payloadBytes.Count == 0) return;

            var payload = Encoding.UTF8.GetString(payloadBytes.Array, payloadBytes.Offset, payloadBytes.Count);
            var topic = e.ApplicationMessage.Topic;

            // 严格解析 topic: mining/nav/vehicle/{id}/position 或 mining/nav/vehicle/{id}/status
            var segments = topic.Split('/');
            if (segments.Length != 5 || segments[0] != "mining" || segments[1] != "nav" || segments[2] != "vehicle")
                return;

            if (!int.TryParse(segments[3], out var vehicleIdFromTopic))
                return;

            var suffix = segments[4];
            if (suffix != "position" && suffix != "status")
                return;

            using var scope = _scopeFactory.CreateScope();
            var vehicleService = scope.ServiceProvider.GetRequiredService<IVehicleService>();
            var alertService = scope.ServiceProvider.GetRequiredService<IAlertService>();

            if (suffix == "position")
            {
                using var doc = JsonDocument.Parse(payload);
                var root = doc.RootElement;

                if (!root.TryGetProperty("vehicleId", out var vidProp)) return;
                if (!root.TryGetProperty("lat", out var latProp)) return;
                if (!root.TryGetProperty("lng", out var lngProp)) return;

                var vehicleId = vidProp.GetInt32();
                if (vehicleId != vehicleIdFromTopic) return; // topic 和 payload 中的 ID 不一致则跳过

                var lat = latProp.GetDouble();
                var lng = lngProp.GetDouble();
                var speed = root.TryGetProperty("speed", out var sp) ? sp.GetDouble() : 0;
                var heading = root.TryGetProperty("heading", out var hd) ? hd.GetDouble() : 0;
                var seq = root.TryGetProperty("seq", out var sq) ? sq.GetInt32() : 0;

                await vehicleService.UpdatePositionAsync(vehicleId, lat, lng, speed, heading, seq);

                // 通过 SignalR 推送给前端
                await _hub.Clients.All.SendAsync("VehiclePositionUpdated", new
                {
                    vehicleId, lat, lng, speed, heading, timestamp = DateTime.UtcNow
                });
            }
            else if (suffix == "status")
            {
                using var doc = JsonDocument.Parse(payload);
                var root = doc.RootElement;

                if (!root.TryGetProperty("vehicleId", out var vidProp)) return;
                if (!root.TryGetProperty("loadStatus", out var lsProp)) return;

                var vehicleId = vidProp.GetInt32();
                if (vehicleId != vehicleIdFromTopic) return;

                var loadStatus = lsProp.GetString() ?? "empty";

                await vehicleService.UpdateLoadStatusAsync(vehicleId, loadStatus);

                await _hub.Clients.All.SendAsync("VehicleStatusUpdated", new
                {
                    vehicleId, loadStatus
                });
            }
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "MQTT 消息处理跳过 (非预期消息格式)");
        }
    }
}
