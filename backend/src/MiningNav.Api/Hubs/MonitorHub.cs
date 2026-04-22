using Microsoft.AspNetCore.SignalR;

namespace MiningNav.Api.Hubs;

public class MonitorHub : Hub
{
    // 纯推送 Hub，后端通过 IHubContext<MonitorHub> 向客户端推送事件
    // 客户端监听的事件:
    //   VehiclePositionUpdated
    //   VehicleStatusUpdated
    //   DispatchCreated
    //   DispatchStatusChanged
    //   DeviationAlert
    //   RoadUpdated
}
