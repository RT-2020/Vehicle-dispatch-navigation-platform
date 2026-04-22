-- 迁移: 为 vehicles 表添加 current_elevation 列
-- 执行时间: 2026-04-22
-- 说明: 支持车辆实时高程数据，使 3D 地图渲染能正确显示车辆海拔位置

ALTER TABLE vehicles ADD COLUMN IF NOT EXISTS current_elevation DOUBLE PRECISION DEFAULT 0;

-- 根据车辆所在位置更新初始高程（基于最近节点的高程）
UPDATE vehicles v SET current_elevation = COALESCE(
    (SELECT rn.elevation FROM road_nodes rn
     WHERE rn.geom IS NOT NULL
     ORDER BY ST_Distance(rn.geom, ST_SetSRID(ST_MakePoint(v.current_lng, v.current_lat), 4326))
     LIMIT 1),
    0
)
WHERE v.current_lat IS NOT NULL AND v.current_lng IS NOT NULL;
