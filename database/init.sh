#!/bin/bash
# ================================================================
# 矿区车辆调度导航平台 - 数据库初始化 (Linux/Mac)
# ================================================================

export PGPASSWORD=123456789
PSQL=psql
DBNAME=mining_nav
PGHOST=localhost
PGPORT=5432
PGUSER=postgres

echo "================================================"
echo "  矿区车辆调度导航平台 - 数据库初始化"
echo "================================================"
echo ""

echo "[1/4] 创建数据库 $DBNAME ..."
$PSQL -U $PGUSER -h $PGHOST -p $PGPORT -c "CREATE DATABASE $DBNAME;" 2>/dev/null || echo "数据库可能已存在，继续..."

echo "[2/4] 执行 Schema..."
$PSQL -U $PGUSER -h $PGHOST -p $PGPORT -d $DBNAME -f 01-schema.sql || { echo "Schema 执行失败！"; exit 1; }

echo "[3/4] 导入种子数据..."
$PSQL -U $PGUSER -h $PGHOST -p $PGPORT -d $DBNAME -f 03-seed-data.sql || { echo "种子数据导入失败！"; exit 1; }

echo "[4/4] 构建 pgRouting 拓扑..."
$PSQL -U $PGUSER -h $PGHOST -p $PGPORT -d $DBNAME -f 02-pgrouting-topology.sql || { echo "拓扑构建失败！"; exit 1; }

echo ""
echo "================================================"
echo "  数据库初始化完成！"
echo "  数据库: $DBNAME"
echo "================================================"
