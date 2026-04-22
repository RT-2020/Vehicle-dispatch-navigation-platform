-- ============================================================
-- 矿区车辆调度导航平台 - 数据库 Schema
-- PostgreSQL + PostGIS + pgRouting
-- ============================================================

-- 启用必要扩展
CREATE EXTENSION IF NOT EXISTS postgis;
CREATE EXTENSION IF NOT EXISTS pgRouting;

-- -----------------------------------------------------------
-- 1. 矿用车辆表
-- -----------------------------------------------------------
CREATE TABLE vehicles (
    id SERIAL PRIMARY KEY,
    plate_number VARCHAR(20) NOT NULL UNIQUE,
    vehicle_type VARCHAR(20) NOT NULL DEFAULT 'dump_truck',
    load_status VARCHAR(10) NOT NULL DEFAULT 'empty',
    current_lat DOUBLE PRECISION,
    current_lng DOUBLE PRECISION,
    current_elevation DOUBLE PRECISION DEFAULT 0,
    current_speed DOUBLE PRECISION DEFAULT 0,
    current_heading DOUBLE PRECISION DEFAULT 0,
    last_position_time TIMESTAMP WITH TIME ZONE,
    status VARCHAR(10) NOT NULL DEFAULT 'offline',
    created_at TIMESTAMP WITH TIME ZONE DEFAULT NOW(),
    updated_at TIMESTAMP WITH TIME ZONE DEFAULT NOW()
);

-- -----------------------------------------------------------
-- 2. 路网节点 (pgRouting 顶点)
-- -----------------------------------------------------------
CREATE TABLE road_nodes (
    id SERIAL PRIMARY KEY,
    name VARCHAR(50),
    node_type VARCHAR(20) DEFAULT 'junction',
    elevation DOUBLE PRECISION,
    geom GEOMETRY(PointZ, 4326)
);

-- -----------------------------------------------------------
-- 3. 路网边 (pgRouting 边 — 核心路由表)
-- cost_empty / cost_loaded: 空载/满载正向成本
-- reverse_cost_empty / reverse_cost_loaded: 空载/满载反向成本
-- ramp 类型满载上坡成本显著高于空载下坡
-- -----------------------------------------------------------
CREATE TABLE road_edges (
    id SERIAL PRIMARY KEY,
    source INTEGER NOT NULL,
    target INTEGER NOT NULL,
    road_name VARCHAR(50),
    road_type VARCHAR(20) NOT NULL DEFAULT 'main_haul',
    cost_empty DOUBLE PRECISION NOT NULL,
    cost_loaded DOUBLE PRECISION NOT NULL,
    reverse_cost_empty DOUBLE PRECISION NOT NULL DEFAULT -1,
    reverse_cost_loaded DOUBLE PRECISION NOT NULL DEFAULT -1,
    max_weight DOUBLE PRECISION,
    status VARCHAR(10) NOT NULL DEFAULT 'open',
    geom GEOMETRY(LineStringZ, 4326),
    created_at TIMESTAMP WITH TIME ZONE DEFAULT NOW(),
    updated_at TIMESTAMP WITH TIME ZONE DEFAULT NOW()
);

-- -----------------------------------------------------------
-- 4. 调度任务表
-- -----------------------------------------------------------
CREATE TABLE dispatch_tasks (
    id SERIAL PRIMARY KEY,
    vehicle_id INTEGER REFERENCES vehicles(id),
    destination_node_id INTEGER REFERENCES road_nodes(id),
    route_geom GEOMETRY(LineStringZ, 4326),
    route_distance DOUBLE PRECISION,
    route_duration DOUBLE PRECISION,
    route_node_ids INTEGER[],
    route_edge_ids INTEGER[],
    status VARCHAR(20) NOT NULL DEFAULT 'assigned',
    assigned_at TIMESTAMP WITH TIME ZONE DEFAULT NOW(),
    completed_at TIMESTAMP WITH TIME ZONE,
    created_by VARCHAR(50) DEFAULT 'dispatcher'
);

-- -----------------------------------------------------------
-- 5. 车辆位置历史表（支持断网补传去重）
-- -----------------------------------------------------------
CREATE TABLE vehicle_position_history (
    id BIGSERIAL PRIMARY KEY,
    vehicle_id INTEGER NOT NULL REFERENCES vehicles(id),
    lat DOUBLE PRECISION NOT NULL,
    lng DOUBLE PRECISION NOT NULL,
    elevation DOUBLE PRECISION DEFAULT 0,
    speed DOUBLE PRECISION,
    heading DOUBLE PRECISION,
    seq INTEGER NOT NULL,
    recorded_at TIMESTAMP WITH TIME ZONE NOT NULL,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT NOW()
);

-- -----------------------------------------------------------
-- 6. 偏航告警表
-- -----------------------------------------------------------
CREATE TABLE deviation_alerts (
    id SERIAL PRIMARY KEY,
    vehicle_id INTEGER NOT NULL REFERENCES vehicles(id),
    dispatch_task_id INTEGER REFERENCES dispatch_tasks(id),
    deviation_distance DOUBLE PRECISION NOT NULL,
    threshold DOUBLE PRECISION NOT NULL DEFAULT 20.0,
    lat DOUBLE PRECISION,
    lng DOUBLE PRECISION,
    is_resolved BOOLEAN DEFAULT FALSE,
    created_at TIMESTAMP WITH TIME ZONE DEFAULT NOW()
);

-- -----------------------------------------------------------
-- 索引
-- -----------------------------------------------------------
CREATE INDEX idx_vehicles_status ON vehicles(status);
CREATE INDEX idx_road_edges_source ON road_edges(source);
CREATE INDEX idx_road_edges_target ON road_edges(target);
CREATE INDEX idx_road_edges_status ON road_edges(status);
CREATE INDEX idx_dispatch_tasks_status ON dispatch_tasks(status);
CREATE INDEX idx_dispatch_tasks_vehicle ON dispatch_tasks(vehicle_id);
CREATE INDEX idx_position_history_vehicle_time ON vehicle_position_history(vehicle_id, recorded_at DESC);
CREATE INDEX idx_alerts_resolved ON deviation_alerts(is_resolved);
CREATE INDEX idx_alerts_vehicle ON deviation_alerts(vehicle_id);
