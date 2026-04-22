-- ============================================================
-- 矿区车辆调度导航平台 - 演示数据 (3D 高程版)
-- 露天矿区路网 + 车辆初始数据
-- 坐标中心: 40.65°N, 109.85°E (内蒙古包头附近)
-- 高程模型: 5 层台阶式露天矿场, 每层高差 20m
--   第 1 层 (卸载区) = 1250m
--   第 2 层          = 1230m
--   第 3 层          = 1210m
--   第 4 层          = 1190m
--   第 5 层 (装载区) = 1170m
-- ============================================================

-- 重置序列（方便重复执行）
ALTER SEQUENCE road_nodes_id_seq RESTART WITH 1;
ALTER SEQUENCE road_edges_id_seq RESTART WITH 1;
ALTER SEQUENCE vehicles_id_seq RESTART WITH 1;

-- ============================================================
-- 路网节点 (20 个) — 带 3D 高程
-- 布局: 5 层台阶式露天矿场，西→东，上→下
-- ============================================================
INSERT INTO road_nodes (id, name, node_type, elevation, geom) VALUES
-- 第 1 层: 卸载区 (顶部, crusher/排土场) 高程 1250m
(1,  '卸载站A',   'unloading_point', 1250, ST_SetSRID(ST_MakePoint(109.8470, 40.6560, 1250), 4326)),
(2,  '顶部交叉',  'junction',        1250, ST_SetSRID(ST_MakePoint(109.8500, 40.6560, 1250), 4326)),
(3,  '卸载站B',   'unloading_point', 1250, ST_SetSRID(ST_MakePoint(109.8530, 40.6560, 1250), 4326)),

-- 第 2 层: 高程 1230m
(4,  '上部西侧',  'junction',        1230, ST_SetSRID(ST_MakePoint(109.8470, 40.6535, 1230), 4326)),
(5,  '上部中间',  'junction',        1230, ST_SetSRID(ST_MakePoint(109.8500, 40.6535, 1230), 4326)),
(6,  '上部东侧',  'junction',        1230, ST_SetSRID(ST_MakePoint(109.8530, 40.6535, 1230), 4326)),

-- 第 3 层: 高程 1210m
(7,  '中部西侧',  'junction',        1210, ST_SetSRID(ST_MakePoint(109.8470, 40.6510, 1210), 4326)),
(8,  '中部中间',  'junction',        1210, ST_SetSRID(ST_MakePoint(109.8500, 40.6510, 1210), 4326)),
(9,  '中部东侧',  'junction',        1210, ST_SetSRID(ST_MakePoint(109.8530, 40.6510, 1210), 4326)),

-- 第 4 层: 高程 1190m
(10, '下部西侧',  'junction',        1190, ST_SetSRID(ST_MakePoint(109.8470, 40.6485, 1190), 4326)),
(11, '下部中间',  'junction',        1190, ST_SetSRID(ST_MakePoint(109.8500, 40.6485, 1190), 4326)),
(12, '下部东侧',  'junction',        1190, ST_SetSRID(ST_MakePoint(109.8530, 40.6485, 1190), 4326)),

-- 第 5 层: 装载区 (底部, 挖掘点) 高程 1170m
(13, '装载点A',   'loading_point',   1170, ST_SetSRID(ST_MakePoint(109.8470, 40.6460, 1170), 4326)),
(14, '底部交叉',  'junction',        1170, ST_SetSRID(ST_MakePoint(109.8500, 40.6460, 1170), 4326)),
(15, '装载点B',   'loading_point',   1170, ST_SetSRID(ST_MakePoint(109.8530, 40.6460, 1170), 4326)),

-- 辅助节点 (高程按邻近层位插值)
(16, '维修区',    'junction',        1235, ST_SetSRID(ST_MakePoint(109.8455, 40.6540, 1235), 4326)),
(17, '炸药库',    'junction',        1195, ST_SetSRID(ST_MakePoint(109.8550, 40.6490, 1195), 4326)),
(18, '备用装载',  'junction',        1175, ST_SetSRID(ST_MakePoint(109.8460, 40.6470, 1175), 4326)),
(19, '服务区',    'junction',        1220, ST_SetSRID(ST_MakePoint(109.8510, 40.6520, 1220), 4326)),
(20, '备用通道',  'junction',        1185, ST_SetSRID(ST_MakePoint(109.8465, 40.6490, 1185), 4326));


-- ============================================================
-- 路网边 (30 条) — 3D LineStringZ
--
-- 成本设计:
--   main_haul:  空载 3, 满载 4 (平坦, 差异小)
--   ramp:       正向(下坡) 空载2/满载3, 反向(上坡) 空载5/满载12 (坡度影响大)
--   service:    空载 4, 满载 6
--   access:     空载 3, 满载 4
--
-- source=上层节点, target=下层节点 → 正向=下坡, 反向=上坡
-- ============================================================

-- ---------- 水平主运输道 (main_haul) — 同层内高程相同 ----------
INSERT INTO road_edges (id, source, target, road_name, road_type, cost_empty, cost_loaded, reverse_cost_empty, reverse_cost_loaded, status, geom) VALUES
(1,  1, 2,  '顶部西段',   'main_haul', 3, 4, 3, 4, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8470,40.6560,1250), ST_MakePoint(109.8500,40.6560,1250)), 4326)),
(2,  2, 3,  '顶部东段',   'main_haul', 3, 4, 3, 4, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8500,40.6560,1250), ST_MakePoint(109.8530,40.6560,1250)), 4326)),
(3,  4, 5,  '上部西段',   'main_haul', 3, 4, 3, 4, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8470,40.6535,1230), ST_MakePoint(109.8500,40.6535,1230)), 4326)),
(4,  5, 6,  '上部东段',   'main_haul', 3, 4, 3, 4, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8500,40.6535,1230), ST_MakePoint(109.8530,40.6535,1230)), 4326)),
(5,  7, 8,  '中部西段',   'main_haul', 3, 4, 3, 4, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8470,40.6510,1210), ST_MakePoint(109.8500,40.6510,1210)), 4326)),
(6,  8, 9,  '中部东段',   'main_haul', 3, 4, 3, 4, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8500,40.6510,1210), ST_MakePoint(109.8530,40.6510,1210)), 4326)),
(7,  10, 11, '下部西段',  'main_haul', 3, 4, 3, 4, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8470,40.6485,1190), ST_MakePoint(109.8500,40.6485,1190)), 4326)),
(8,  11, 12, '下部东段',  'main_haul', 3, 4, 3, 4, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8500,40.6485,1190), ST_MakePoint(109.8530,40.6485,1190)), 4326)),
(9,  13, 14, '底部西段',  'main_haul', 3, 4, 3, 4, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8470,40.6460,1170), ST_MakePoint(109.8500,40.6460,1170)), 4326)),
(10, 14, 15, '底部东段',  'main_haul', 3, 4, 3, 4, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8500,40.6460,1170), ST_MakePoint(109.8530,40.6460,1170)), 4326));

-- ---------- 坡道 (ramp) — 跨层连接, 高程随层位变化 ----------
-- source=上层, target=下层 → 正向=下坡(便宜), 反向=上坡(贵)
-- 满载上坡 reverse_cost_loaded=12，显著高于空载上坡 reverse_cost_empty=5
-- 这使得 pgRouting 为满载和空载车辆计算不同路线
INSERT INTO road_edges (id, source, target, road_name, road_type, cost_empty, cost_loaded, reverse_cost_empty, reverse_cost_loaded, status, geom) VALUES
(11, 1, 4,  '西侧坡道1',  'ramp', 2, 3, 5, 12, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8470,40.6560,1250), ST_MakePoint(109.8470,40.6535,1230)), 4326)),
(12, 3, 6,  '东侧坡道1',  'ramp', 2, 3, 5, 12, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8530,40.6560,1250), ST_MakePoint(109.8530,40.6535,1230)), 4326)),
(13, 2, 5,  '中间坡道1',  'ramp', 2, 3, 5, 12, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8500,40.6560,1250), ST_MakePoint(109.8500,40.6535,1230)), 4326)),
(14, 4, 7,  '西侧坡道2',  'ramp', 2, 3, 5, 12, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8470,40.6535,1230), ST_MakePoint(109.8470,40.6510,1210)), 4326)),
(15, 6, 9,  '东侧坡道2',  'ramp', 2, 3, 5, 12, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8530,40.6535,1230), ST_MakePoint(109.8530,40.6510,1210)), 4326)),
(16, 5, 8,  '中间坡道2',  'ramp', 2, 3, 5, 12, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8500,40.6535,1230), ST_MakePoint(109.8500,40.6510,1210)), 4326)),
(17, 7, 10, '西侧坡道3',  'ramp', 2, 3, 5, 12, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8470,40.6510,1210), ST_MakePoint(109.8470,40.6485,1190)), 4326)),
(18, 9, 12, '东侧坡道3',  'ramp', 2, 3, 5, 12, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8530,40.6510,1210), ST_MakePoint(109.8530,40.6485,1190)), 4326)),
(19, 8, 11, '中间坡道3',  'ramp', 2, 3, 5, 12, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8500,40.6510,1210), ST_MakePoint(109.8500,40.6485,1190)), 4326)),
(20, 10, 13, '西侧坡道4', 'ramp', 2, 3, 5, 12, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8470,40.6485,1190), ST_MakePoint(109.8470,40.6460,1170)), 4326)),
(21, 12, 15, '东侧坡道4', 'ramp', 2, 3, 5, 12, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8530,40.6485,1190), ST_MakePoint(109.8530,40.6460,1170)), 4326)),
(22, 11, 14, '中间坡道4', 'ramp', 2, 3, 5, 12, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8500,40.6485,1190), ST_MakePoint(109.8500,40.6460,1170)), 4326));

-- ---------- 服务道路 (service) — 跨层/偏移连接 ----------
INSERT INTO road_edges (id, source, target, road_name, road_type, cost_empty, cost_loaded, reverse_cost_empty, reverse_cost_loaded, status, geom) VALUES
(23, 4, 16,  '维修通道',   'service', 4, 6, 4, 6, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8470,40.6535,1230), ST_MakePoint(109.8455,40.6540,1235)), 4326)),
(24, 12, 17, '炸药库通道', 'service', 5, 7, 5, 7, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8530,40.6485,1190), ST_MakePoint(109.8550,40.6490,1195)), 4326)),
(25, 8, 19,  '服务区通道', 'service', 4, 6, 4, 6, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8500,40.6510,1210), ST_MakePoint(109.8510,40.6520,1220)), 4326)),
(26, 10, 20, '备用通道上', 'service', 4, 6, 4, 6, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8470,40.6485,1190), ST_MakePoint(109.8465,40.6490,1185)), 4326)),
(27, 20, 18, '备用通道下', 'service', 4, 6, 4, 6, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8465,40.6490,1185), ST_MakePoint(109.8460,40.6470,1175)), 4326));

-- ---------- 通道 (access) ----------
INSERT INTO road_edges (id, source, target, road_name, road_type, cost_empty, cost_loaded, reverse_cost_empty, reverse_cost_loaded, status, geom) VALUES
(28, 13, 18, '装载区连接', 'access', 2, 3, 2, 3, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8470,40.6460,1170), ST_MakePoint(109.8460,40.6470,1175)), 4326)),
(29, 19, 6,  '服务区出口', 'access', 3, 4, 3, 4, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8510,40.6520,1220), ST_MakePoint(109.8530,40.6535,1230)), 4326)),
(30, 19, 8,  '服务区入口', 'access', 3, 4, 3, 4, 'open',
     ST_SetSRID(ST_MakeLine(ST_MakePoint(109.8510,40.6520,1220), ST_MakePoint(109.8500,40.6510,1210)), 4326));

-- 重置边序列
SELECT setval('road_edges_id_seq', (SELECT MAX(id) FROM road_edges));


-- ============================================================
-- 演示车辆 (10 辆矿卡)
-- 初始分布在路网各节点附近，高程跟随节点所在层位
-- ============================================================
INSERT INTO vehicles (id, plate_number, vehicle_type, load_status, current_lat, current_lng, current_elevation, current_speed, current_heading, status) VALUES
(1,  '蒙A-0001', 'dump_truck', 'empty',   40.6560, 109.8470, 1250, 0, 0,   'online'),
(2,  '蒙A-0002', 'dump_truck', 'loaded',  40.6460, 109.8470, 1170, 0, 0,   'online'),
(3,  '蒙A-0003', 'dump_truck', 'empty',   40.6560, 109.8500, 1250, 0, 0,   'online'),
(4,  '蒙A-0004', 'dump_truck', 'loaded',  40.6460, 109.8530, 1170, 0, 0,   'online'),
(5,  '蒙A-0005', 'dump_truck', 'empty',   40.6535, 109.8500, 1230, 0, 0,   'online'),
(6,  '蒙A-0006', 'dump_truck', 'empty',   40.6510, 109.8470, 1210, 0, 0,   'online'),
(7,  '蒙A-0007', 'dump_truck', 'loaded',  40.6510, 109.8530, 1210, 0, 0,   'online'),
(8,  '蒙A-0008', 'dump_truck', 'empty',   40.6485, 109.8500, 1190, 0, 0,   'online'),
(9,  '蒙A-0009', 'dump_truck', 'empty',   40.6460, 109.8500, 1170, 0, 0,   'offline'),
(10, '蒙A-0010', 'dump_truck', 'empty',   40.6540, 109.8455, 1235, 0, 0,   'offline');

SELECT setval('vehicles_id_seq', (SELECT MAX(id) FROM vehicles));
