<template>
  <div class="panel">
    <!-- 头部 -->
    <div class="panel-header">
      <div class="header-title">
        <svg class="header-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <path d="M12 2L2 7l10 5 10-5-10-5zM2 17l10 5 10-5M2 12l10 5 10-5"/>
        </svg>
        <span>智能调度中心</span>
      </div>
      <span class="header-count" v-if="store.activeTasks.length">
        {{ store.activeTasks.filter(t => t.status === 'in_progress').length }} 执行中
      </span>
    </div>

    <!-- 调度表单 -->
    <div class="section">
      <div class="section-title">
        <span class="section-dot dot-blue"></span>
        新建调度
      </div>

      <div class="form-group">
        <label class="form-label">选择车辆</label>
        <select v-model="selectedVehicleId" class="form-select">
          <option :value="null">-- 请选择车辆 --</option>
          <option v-for="v in store.vehicleList" :key="v.id" :value="v.id">
            {{ v.plateNumber }}
            {{ v.loadStatus === 'loaded' ? '(满载)' : '(空载)' }}
          </option>
        </select>
        <div v-if="selectedVehicle" class="vehicle-chip">
          <span class="chip-dot" :class="selectedVehicle.status === 'offline' ? 'dot-gray' : (selectedVehicle.loadStatus === 'loaded' ? 'dot-orange' : 'dot-green')"></span>
          <span>{{ selectedVehicle.status === 'offline' ? '离线' : '在线' }}</span>
          <span class="chip-sep">|</span>
          <span>{{ selectedVehicle.currentSpeed.toFixed(0) }} km/h</span>
        </div>
      </div>

      <div class="form-group">
        <label class="form-label">目标节点</label>
        <select v-model="selectedNodeId" class="form-select">
          <option :value="null">-- 请选择目的地 --</option>
          <optgroup label="装卸点">
            <option v-for="n in nodesByType('loading_point')" :key="n.id" :value="n.id">
              {{ n.name || '节点' + n.id }}
            </option>
            <option v-for="n in nodesByType('unloading_point')" :key="n.id" :value="n.id">
              {{ n.name || '节点' + n.id }}
            </option>
          </optgroup>
          <optgroup label="交叉路口">
            <option v-for="n in nodesByType('junction')" :key="n.id" :value="n.id">
              {{ n.name || '节点' + n.id }}
            </option>
          </optgroup>
        </select>
      </div>

      <div class="form-actions">
        <button @click="calculateRoute" :disabled="!canCalculate" class="btn btn-outline">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" width="14" height="14">
            <path d="M9 20l-5.447-2.724A1 1 0 013 16.382V5.618a1 1 0 011.447-.894L9 7m0 13l6-3m-6 3V7m6 10l4.553 2.276A1 1 0 0021 18.382V7.618a1 1 0 00-.553-.894L15 4m0 13V4m0 0L9 7"/>
          </svg>
          计算路线
        </button>
        <button @click="createDispatch" :disabled="!canDispatch" class="btn btn-primary">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" width="14" height="14">
            <path d="M13 10V3L4 14h7v7l9-11h-7z"/>
          </svg>
          派发任务
        </button>
      </div>

      <div v-if="routeResult" class="route-info">
        <div class="route-stat">
          <span class="route-value">{{ routeResult.distance.toFixed(0) }}</span>
          <span class="route-unit">米</span>
        </div>
        <div class="route-divider"></div>
        <div class="route-stat">
          <span class="route-value">{{ routeResult.nodeIds.length }}</span>
          <span class="route-unit">途经节点</span>
        </div>
      </div>
    </div>

    <!-- 活跃任务 -->
    <div class="section">
      <div class="section-title">
        <span class="section-dot dot-orange"></span>
        活跃任务
        <span class="task-count" v-if="store.activeTasks.length">{{ store.activeTasks.length }}</span>
      </div>

      <div class="task-list">
        <div v-for="t in store.activeTasks" :key="t.id"
          class="task-card"
          :class="{ 'task-card-active': t.status === 'in_progress' }"
          @click="showTaskDetail(t)">
          <div class="task-card-top">
            <span class="task-plate">{{ t.vehiclePlate || '车' + t.vehicleId }}</span>
            <span class="task-status-badge" :class="'tsb-' + t.status">
              {{ statusLabel(t.status) }}
            </span>
          </div>
          <div class="task-card-dest" v-if="t.destinationName">
            → {{ t.destinationName }}
          </div>
          <div class="task-card-bottom">
            <span v-if="t.routeDistance" class="task-dist">{{ (t.routeDistance / 1000).toFixed(1) }} km</span>
            <button @click.stop="cancelTask(t.id)" class="btn-cancel"
              v-if="t.status === 'assigned' || t.status === 'in_progress'">
              取消
            </button>
          </div>
        </div>
        <div v-if="store.activeTasks.length === 0" class="empty-state">
          暂无活跃任务
        </div>
      </div>
    </div>

    <!-- 路网操作 -->
    <div class="section">
      <div class="section-title collapsible" @click="showRoadOps = !showRoadOps">
        <span class="section-dot dot-green"></span>
        路网操作
        <span class="collapse-icon" :class="{ 'collapsed': !showRoadOps }">&#9662;</span>
      </div>
      <div v-if="showRoadOps" class="road-ops">
        <button @click="toggleRoadStatus" class="btn btn-sm btn-outline" :class="{ 'btn-active': roadEditMode === 'block' }">
          {{ roadEditMode === 'block' ? '点击道路封堵中...' : '封堵道路' }}
        </button>
        <button @click="toggleRoadStatus2" class="btn btn-sm btn-outline" :class="{ 'btn-active': roadEditMode === 'unblock' }">
          {{ roadEditMode === 'unblock' ? '点击道路开通中...' : '开通道路' }}
        </button>
      </div>
    </div>

    <!-- 任务详情弹窗 -->
    <Teleport to="body">
      <div v-if="detailTask" class="modal-overlay" @click.self="detailTask = null">
        <div class="modal-card">
          <div class="modal-header">
            <div>
              <div class="modal-title">任务 #{{ detailTask.id }}</div>
              <div class="modal-sub">{{ detailTask.vehiclePlate || '车' + detailTask.vehicleId }}</div>
            </div>
            <button class="modal-close" @click="detailTask = null">&times;</button>
          </div>
          <div class="modal-body">
            <div class="detail-row">
              <span class="detail-label">目的地</span>
              <span>{{ detailTask.destinationName || '节点' + detailTask.destinationNodeId }}</span>
            </div>
            <div class="detail-row">
              <span class="detail-label">状态</span>
              <span class="task-status-badge" :class="'tsb-' + detailTask.status">{{ statusLabel(detailTask.status) }}</span>
            </div>
            <div class="detail-row">
              <span class="detail-label">路线距离</span>
              <span>{{ detailTask.routeDistance ? (detailTask.routeDistance / 1000).toFixed(2) + ' km' : '-' }}</span>
            </div>
            <div class="detail-row">
              <span class="detail-label">预计用时</span>
              <span>{{ detailTask.routeDuration ? detailTask.routeDuration.toFixed(0) + ' 秒' : '-' }}</span>
            </div>
            <div class="detail-row">
              <span class="detail-label">派发时间</span>
              <span>{{ formatTime(detailTask.assignedAt) }}</span>
            </div>
            <div class="detail-row" v-if="detailTask.completedAt">
              <span class="detail-label">完成时间</span>
              <span>{{ formatTime(detailTask.completedAt) }}</span>
            </div>
          </div>
          <div class="modal-actions">
            <button v-if="detailTask.status === 'assigned' || detailTask.status === 'in_progress'"
              class="btn btn-danger" @click="cancelTask(detailTask!.id); detailTask = null">
              取消任务
            </button>
            <button class="btn btn-primary" @click="flyToTask(detailTask!); detailTask = null">
              定位车辆
            </button>
          </div>
        </div>
      </div>
    </Teleport>
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import type { RouteResult, DispatchTask } from '../types'
import { routesApi, dispatchApi } from '../api'
import { useVehicleStore } from '../stores/useVehicleStore'

const props = defineProps<{ cesiumMap: any }>()
const store = useVehicleStore()

const selectedVehicleId = ref<number | null>(null)
const selectedNodeId = ref<number | null>(null)
const routeResult = ref<RouteResult | null>(null)
const roadEditMode = ref<string | null>(null)
const detailTask = ref<DispatchTask | null>(null)
const showRoadOps = ref(false)

const nodes = ref<any[]>([
  { id: 1, name: '卸载站A', nodeType: 'unloading_point' },
  { id: 3, name: '卸载站B', nodeType: 'unloading_point' },
  { id: 13, name: '装载点A', nodeType: 'loading_point' },
  { id: 15, name: '装载点B', nodeType: 'loading_point' },
  { id: 2, name: '顶部交叉', nodeType: 'junction' },
  { id: 5, name: '上部中间', nodeType: 'junction' },
  { id: 8, name: '中部中间', nodeType: 'junction' },
  { id: 11, name: '下部中间', nodeType: 'junction' },
  { id: 14, name: '底部交叉', nodeType: 'junction' },
])

const canCalculate = computed(() => selectedVehicleId.value && selectedNodeId.value)
const canDispatch = computed(() => canCalculate.value && routeResult.value)

const selectedVehicle = computed(() => {
  if (!selectedVehicleId.value) return null
  return store.vehicles.get(selectedVehicleId.value) || null
})

function nodesByType(type: string) {
  return nodes.value.filter(n => n.nodeType === type)
}

const statusLabel = (s: string) => {
  const m: Record<string, string> = { assigned: '已派发', in_progress: '执行中', completed: '已完成', cancelled: '已取消' }
  return m[s] || s
}

const formatTime = (iso: string) => {
  if (!iso) return '-'
  const d = new Date(iso)
  return d.toLocaleTimeString('zh-CN', { hour: '2-digit', minute: '2-digit', second: '2-digit' })
}

onMounted(async () => {
  await store.refreshTasks()
})

async function calculateRoute() {
  if (!selectedVehicleId.value || !selectedNodeId.value) return
  const v = store.vehicles.get(selectedVehicleId.value)
  if (!v) return
  try {
    routeResult.value = await routesApi.calculate(
      selectedVehicleId.value, selectedNodeId.value, v.loadStatus
    )
    props.cesiumMap?.showRouteFromVehicle(selectedVehicleId.value, routeResult.value)
  } catch (e: any) {
    alert('路线计算失败: ' + (e.response?.data?.message || e.message))
  }
}

async function createDispatch() {
  if (!selectedVehicleId.value || !selectedNodeId.value) return
  try {
    await dispatchApi.create(selectedVehicleId.value, selectedNodeId.value)
    await store.refreshTasks()
    routeResult.value = null
    props.cesiumMap?.clearRoute()
  } catch (e: any) {
    alert('派发失败: ' + (e.response?.data?.message || e.message))
  }
}

async function cancelTask(id: number) {
  try {
    await dispatchApi.updateStatus(id, 'cancelled')
    store.updateTaskStatus(id, 'cancelled')
  } catch {}
}

function flyToTask(t: DispatchTask) {
  const v = store.vehicles.get(t.vehicleId)
  if (v?.currentLat && v?.currentLng) {
    const C = (window as any).Cesium
    const elev = (v.currentElevation || 1200) + 600
    props.cesiumMap?.viewer?.camera.flyTo({
      destination: C.Cartesian3.fromDegrees(v.currentLng, v.currentLat, elev),
      orientation: { heading: 0, pitch: C.Math.toRadians(-45), roll: 0 },
      duration: 1
    })
  }
}

function showTaskDetail(t: DispatchTask) {
  detailTask.value = t
  flyToTask(t)
}

function toggleRoadStatus() {
  roadEditMode.value = roadEditMode.value === 'block' ? null : 'block'
}

function toggleRoadStatus2() {
  roadEditMode.value = roadEditMode.value === 'unblock' ? null : 'unblock'
}

defineExpose({ store })
</script>

<style scoped>
/* ======== 主面板 ======== */
.panel {
  position: absolute;
  left: 12px;
  top: 12px;
  z-index: 10;
  width: 300px;
  background: rgba(12, 16, 26, 0.94);
  backdrop-filter: blur(12px);
  border: 1px solid rgba(79, 195, 247, 0.15);
  border-radius: 12px;
  max-height: 92vh;
  overflow-y: auto;
  color: #e0e0e0;
  font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', sans-serif;
  scrollbar-width: thin;
  scrollbar-color: rgba(79,195,247,0.2) transparent;
}
.panel::-webkit-scrollbar { width: 4px; }
.panel::-webkit-scrollbar-thumb { background: rgba(79,195,247,0.2); border-radius: 2px; }

/* ======== 头部 ======== */
.panel-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 14px 16px;
  border-bottom: 1px solid rgba(79, 195, 247, 0.12);
  background: linear-gradient(135deg, rgba(79, 195, 247, 0.08), transparent);
}
.header-title {
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 15px;
  font-weight: 700;
  color: #e0f7fa;
}
.header-icon {
  width: 18px;
  height: 18px;
  color: #4fc3f7;
}
.header-count {
  font-size: 11px;
  color: #ff9800;
  background: rgba(255, 152, 0, 0.12);
  padding: 2px 8px;
  border-radius: 10px;
}

/* ======== 区块 ======== */
.section {
  padding: 12px 16px;
  border-bottom: 1px solid rgba(255, 255, 255, 0.05);
}
.section-title {
  display: flex;
  align-items: center;
  gap: 6px;
  font-size: 12px;
  font-weight: 600;
  color: #90a4ae;
  margin-bottom: 10px;
  text-transform: uppercase;
  letter-spacing: 0.5px;
}
.section-dot {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  display: inline-block;
}
.dot-blue { background: #42a5f5; }
.dot-orange { background: #ff9800; }
.dot-green { background: #66bb6a; }
.dot-gray { background: #78909c; }
.collapsible { cursor: pointer; user-select: none; }
.collapse-icon {
  margin-left: auto;
  font-size: 12px;
  transition: transform 0.2s;
}
.collapse-icon.collapsed { transform: rotate(-90deg); }

/* ======== 表单 ======== */
.form-group { margin-bottom: 10px; }
.form-label {
  display: block;
  font-size: 11px;
  color: #78909c;
  margin-bottom: 4px;
  font-weight: 500;
}
.form-select {
  width: 100%;
  padding: 8px 10px;
  border-radius: 6px;
  border: 1px solid rgba(255, 255, 255, 0.1);
  background: rgba(255, 255, 255, 0.04);
  color: #e0e0e0;
  font-size: 13px;
  outline: none;
  transition: border-color 0.2s;
  -webkit-appearance: none;
}
.form-select:focus { border-color: rgba(79, 195, 247, 0.5); }
.form-select option { background: #1a2030; color: #e0e0e0; }
.vehicle-chip {
  display: flex;
  align-items: center;
  gap: 6px;
  margin-top: 6px;
  font-size: 11px;
  color: #78909c;
}
.chip-dot {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  display: inline-block;
}
.chip-sep { color: #37474f; }

/* ======== 按钮 ======== */
.form-actions {
  display: flex;
  gap: 8px;
  margin-top: 12px;
}
.btn {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  padding: 8px 14px;
  border: none;
  border-radius: 6px;
  cursor: pointer;
  font-size: 12px;
  font-weight: 600;
  transition: all 0.2s;
}
.btn:disabled { opacity: 0.35; cursor: not-allowed; }
.btn-primary {
  flex: 1;
  background: linear-gradient(135deg, #1976d2, #1565c0);
  color: #fff;
}
.btn-primary:not(:disabled):hover { background: linear-gradient(135deg, #1e88e5, #1976d2); }
.btn-outline {
  flex: 1;
  background: transparent;
  border: 1px solid rgba(79, 195, 247, 0.3);
  color: #4fc3f7;
}
.btn-outline:not(:disabled):hover { background: rgba(79, 195, 247, 0.08); }
.btn-danger { background: #c62828; color: #fff; }
.btn-sm { padding: 5px 10px; font-size: 11px; }
.btn-active { background: rgba(79, 195, 247, 0.15); border-color: #4fc3f7; }

/* ======== 路线信息 ======== */
.route-info {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 16px;
  margin-top: 12px;
  padding: 10px;
  background: rgba(33, 150, 243, 0.08);
  border: 1px solid rgba(33, 150, 243, 0.2);
  border-radius: 8px;
}
.route-stat { text-align: center; }
.route-value { font-size: 18px; font-weight: 700; color: #4fc3f7; }
.route-unit { font-size: 10px; color: #78909c; margin-left: 2px; }
.route-divider { width: 1px; height: 28px; background: rgba(79, 195, 247, 0.2); }

/* ======== 任务列表 ======== */
.task-count {
  font-size: 10px;
  background: rgba(255, 152, 0, 0.15);
  color: #ffcc80;
  padding: 1px 7px;
  border-radius: 8px;
  margin-left: auto;
}
.task-list { display: flex; flex-direction: column; gap: 6px; }
.task-card {
  padding: 10px 12px;
  border-radius: 8px;
  border: 1px solid rgba(255, 255, 255, 0.06);
  background: rgba(255, 255, 255, 0.02);
  cursor: pointer;
  transition: all 0.2s;
}
.task-card:hover { background: rgba(255, 255, 255, 0.05); border-color: rgba(79, 195, 247, 0.2); }
.task-card-active { border-left: 3px solid #ff9800; }
.task-card-top {
  display: flex;
  align-items: center;
  justify-content: space-between;
}
.task-plate { font-size: 13px; font-weight: 600; color: #e0e0e0; }
.task-status-badge {
  font-size: 10px;
  padding: 2px 8px;
  border-radius: 10px;
  color: #fff;
  font-weight: 500;
}
.tsb-assigned { background: #1565c0; }
.tsb-in_progress { background: #e65100; }
.tsb-completed { background: #2e7d32; }
.tsb-cancelled { background: #424242; }
.task-card-dest {
  font-size: 12px;
  color: #90a4ae;
  margin-top: 4px;
}
.task-card-bottom {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-top: 6px;
}
.task-dist { font-size: 11px; color: #607d8b; }
.btn-cancel {
  font-size: 10px;
  padding: 2px 8px;
  border: 1px solid rgba(198, 40, 40, 0.4);
  border-radius: 4px;
  background: transparent;
  color: #ef5350;
  cursor: pointer;
  transition: all 0.2s;
}
.btn-cancel:hover { background: rgba(198, 40, 40, 0.15); }
.empty-state {
  text-align: center;
  color: #546e7a;
  font-size: 12px;
  padding: 16px 0;
}
.road-ops {
  display: flex;
  gap: 8px;
}

/* ======== 弹窗 ======== */
.modal-overlay {
  position: fixed;
  inset: 0;
  background: rgba(0, 0, 0, 0.5);
  z-index: 100;
  display: flex;
  align-items: center;
  justify-content: center;
}
.modal-card {
  width: 340px;
  max-width: 90vw;
  background: rgba(14, 18, 28, 0.98);
  border: 1px solid rgba(79, 195, 247, 0.25);
  border-radius: 12px;
  overflow: hidden;
  box-shadow: 0 8px 32px rgba(0, 0, 0, 0.5);
}
.modal-header {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  padding: 14px 18px;
  background: linear-gradient(135deg, rgba(79, 195, 247, 0.1), transparent);
  border-bottom: 1px solid rgba(79, 195, 247, 0.15);
}
.modal-title { font-size: 14px; font-weight: 700; color: #e0f7fa; }
.modal-sub { font-size: 12px; color: #78909c; margin-top: 2px; }
.modal-close {
  background: none;
  border: none;
  color: #546e7a;
  font-size: 22px;
  cursor: pointer;
  line-height: 1;
  padding: 0;
}
.modal-close:hover { color: #fff; }
.modal-body { padding: 14px 18px; }
.detail-row {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 6px 0;
  border-bottom: 1px solid rgba(255, 255, 255, 0.04);
  font-size: 13px;
}
.detail-row:last-child { border-bottom: none; }
.detail-label { color: #607d8b; font-size: 12px; }
.modal-actions {
  display: flex;
  gap: 8px;
  justify-content: flex-end;
  padding: 12px 18px;
  border-top: 1px solid rgba(255, 255, 255, 0.06);
}
</style>
