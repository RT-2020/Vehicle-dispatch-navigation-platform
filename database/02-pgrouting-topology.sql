-- ============================================================
-- pgRouting 拓扑构建
-- 在 seed data 导入后执行
-- ============================================================

-- 构建 road_edges 的拓扑（自动填充 source/target 列）
-- tolerance 0.0001 约等于 11 米，适合矿区路网节点间距
SELECT pgr_createTopology(
    'road_edges',
    0.0001,
    'geom',
    'id',
    'source',
    'target'
);

-- 确保拓扑索引存在
CREATE INDEX IF NOT EXISTS idx_road_edges_source ON road_edges(source);
CREATE INDEX IF NOT EXISTS idx_road_edges_target ON road_edges(target);

-- 为 road_nodes 创建空间索引
CREATE INDEX IF NOT EXISTS idx_road_nodes_geom ON road_nodes USING GIST(geom);

-- 为 road_edges 创建空间索引
CREATE INDEX IF NOT EXISTS idx_road_edges_geom ON road_edges USING GIST(geom);

-- 验证拓扑
SELECT pgr_analyzeGraph('road_edges', 0.0001, 'geom', 'id', 'source', 'target');

-- 测试路由：从节点 1 到节点 13（卸载站A → 装载点A，空载）
-- 应返回非空结果
SELECT '=== 空载路线测试(节点1→13) ===' AS info;
SELECT seq, node, edge, cost, agg_cost
FROM pgr_dijkstra(
    'SELECT id, source, target, cost_empty AS cost, reverse_cost_empty AS reverse_cost FROM road_edges WHERE status = ''open''',
    1, 13, directed := true
);

-- 测试路由：满载（应选择不同路线，避开陡坡）
SELECT '=== 满载路线测试(节点13→1) ===' AS info;
SELECT seq, node, edge, cost, agg_cost
FROM pgr_dijkstra(
    'SELECT id, source, target, cost_loaded AS cost, reverse_cost_loaded AS reverse_cost FROM road_edges WHERE status = ''open''',
    13, 1, directed := true
);
