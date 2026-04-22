@echo off
chcp 65001 >nul 2>&1
echo ================================================
echo   矿区车辆调度导航平台 - 数据库初始化
echo ================================================
echo.

set PGPASSWORD=123456789
set PSQL=psql
set DBNAME=mining_nav
set PGHOST=localhost
set PGPORT=5432
set PGUSER=postgres

echo [1/4] 创建数据库 %DBNAME% ...
%PSQL% -U %PGUSER% -h %PGHOST% -p %PGPORT% -c "CREATE DATABASE %DBNAME%;" 2>nul
if %errorlevel% neq 0 (
    echo 数据库可能已存在，继续执行...
)

echo [2/4] 执行 Schema (01-schema.sql) ...
%PSQL% -U %PGUSER% -h %PGHOST% -p %PGPORT% -d %DBNAME% -f 01-schema.sql
if %errorlevel% neq 0 (
    echo Schema 执行失败！请检查 PostgreSQL 是否运行以及 psql 是否在 PATH 中。
    pause
    exit /b 1
)

echo [3/4] 导入种子数据 (03-seed-data.sql) ...
%PSQL% -U %PGUSER% -h %PGHOST% -p %PGPORT% -d %DBNAME% -f 03-seed-data.sql
if %errorlevel% neq 0 (
    echo 种子数据导入失败！
    pause
    exit /b 1
)

echo [4/4] 构建 pgRouting 拓扑 (02-pgrouting-topology.sql) ...
%PSQL% -U %PGUSER% -h %PGHOST% -p %PGPORT% -d %DBNAME% -f 02-pgrouting-topology.sql
if %errorlevel% neq 0 (
    echo 拓扑构建失败！请确认已安装 pgRouting 扩展。
    pause
    exit /b 1
)

echo.
echo ================================================
echo   数据库初始化完成！
echo   数据库: %DBNAME%
echo   包含: 20个路网节点, 30条道路, 10辆演示车辆
echo ================================================
pause
