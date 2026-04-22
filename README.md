# 矿区车辆调度导航平台

基于 .NET 10 + Vue 3 + Cesium + PostgreSQL/PostGIS + pgRouting + MQTT 的矿区车辆调度导航全平台。

## 技术栈

- **后端**: .NET 10 Web API + EF Core + Npgsql + MQTTnet + SignalR
- **前端**: Vue 3 + TypeScript + Cesium JS + Element Plus
- **数据库**: PostgreSQL + PostGIS (空间数据) + pgRouting (路径规划)
- **IoT 通信**: MQTT (Mosquitto/EMQX)

## 环境要求

- .NET 10 SDK
- Node.js 18+ (推荐 20+)
- PostgreSQL 14+ (需安装 postgis 和 pgrouting 扩展)
- MQTT Broker (测试环境使用公共 broker.emqx.io，生产环境推荐 [Mosquitto](https://mosquitto.org/download/) 或 [EMQX](https://www.emqx.io/))

## 快速开始

### 1. 初始化数据库

确保 PostgreSQL 已安装 PostGIS 和 pgRouting 扩展。

```bash
cd database

# Windows
init.bat

# Linux/Mac
chmod +x init.sh
./init.sh

# 或手动执行:
psql -U postgres -c "CREATE DATABASE mining_nav;"
psql -U postgres -d mining_nav -f 01-schema.sql
psql -U postgres -d mining_nav -f 03-seed-data.sql
psql -U postgres -d mining_nav -f 02-pgrouting-topology.sql
```

数据库连接信息:
- Host: localhost, Port: 5432, Database: mining_nav
- Username: postgres, Password: 123456789

### 2. MQTT 配置

测试环境使用 EMQX 公共 Broker（无需安装）：
- 地址: `broker.emqx.io`
- TCP 端口: 1883
- WebSocket 端口: 8083

生产环境请自建 MQTT Broker（推荐 [Mosquitto](https://mosquitto.org/download/) 或 [EMQX](https://www.emqx.io/)）。

### 3. 启动后端

```bash
cd backend/src/MiningNav.Api
dotnet run
# 后端运行在 http://localhost:5000
# Swagger 文档: http://localhost:5000/swagger
```

### 4. 启动前端

```bash
cd frontend
npm install
npm run dev
# 前端运行在 http://localhost:5173
```

### 5. 打开浏览器

访问 http://localhost:5173

## 项目结构

```
├── database/           # PostgreSQL 数据库脚本
│   ├── 01-schema.sql   # 表结构 (PostGIS + pgRouting)
│   ├── 02-pgrouting-topology.sql  # 路由拓扑构建
│   ├── 03-seed-data.sql           # 演示数据 (路网 + 车辆)
│   ├── init.bat        # Windows 初始化脚本
│   └── init.sh         # Linux/Mac 初始化脚本
├── backend/            # .NET 10 后端 API
│   └── src/MiningNav.Api/
│       ├── Controllers/  # REST API 控制器
│       ├── Services/     # 业务服务 (车辆/路网/路线/调度/MQTT)
│       ├── Models/       # 数据模型 + DTOs
│       ├── Data/         # EF Core DbContext
│       └── Hubs/         # SignalR Hub
├── frontend/           # Vue 3 + Cesium 前端
│   └── src/
│       ├── components/   # CesiumMap, DispatchPanel, AlertList
│       ├── api/          # Axios API 层
│       ├── composables/  # SignalR 组合式函数
│       └── types/        # TypeScript 类型定义
└── README.md
```

## API 接口

| 方法 | 路径 | 说明 |
|------|------|------|
| GET | /api/vehicles | 获取所有车辆 |
| GET | /api/vehicles/{id} | 获取车辆详情 |
| PUT | /api/vehicles/{id}/load-status | 更新载荷状态 |
| GET | /api/roads | 获取路网列表 |
| POST | /api/roads | 创建道路 |
| PUT | /api/roads/{id} | 更新道路 (封堵/开通) |
| DELETE | /api/roads/{id} | 删除道路 |
| POST | /api/roads/rebuild-topology | 重建路由拓扑 |
| POST | /api/routes/calculate | 计算路线 |
| POST | /api/dispatch | 创建调度任务 |
| GET | /api/dispatch | 获取调度任务列表 |
| PUT | /api/dispatch/{id}/status | 更新任务状态 |
| GET | /api/alerts | 获取告警列表 |

## MQTT Topic 结构

| Topic | 方向 | 说明 |
|-------|------|------|
| mining/nav/vehicle/{id}/position | 终端→后端 | 位置上报 |
| mining/nav/vehicle/{id}/status | 终端→后端 | 状态上报 (载荷/油量) |
| mining/nav/vehicle/{id}/command | 后端→终端 | 调度指令下发 |
| mining/nav/vehicle/{id}/route | 后端→终端 | 路线下发 |

## WebSocket 事件 (SignalR)

连接地址: `ws://localhost:5000/hubs/monitor`

| 事件 | 说明 |
|------|------|
| VehiclePositionUpdated | 车辆位置实时更新 |
| VehicleStatusUpdated | 车辆状态更新 |
| DispatchCreated | 新调度任务创建 |
| DispatchStatusChanged | 调度任务状态变更 |
| DeviationAlert | 偏航告警 |
| RoadUpdated | 路网变更 |

## 核心功能

- 3D 地图实时显示所有车辆位置 (Cesium)
- 手动调度：选择车辆和目的地，计算最优路线
- 空载/满载差异化路线 (坡道满载成本 2.4 倍)
- 路网在线编辑 (封堵/开通/新增/删除)
- 实时偏航告警
- MQTT 车辆位置上报 (支持断网补传)
- 200+ 车辆架构预留
