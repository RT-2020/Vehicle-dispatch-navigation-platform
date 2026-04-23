<template>
  <!-- Bug 1 修复：overlay 容器放在 Cesium 容器外部（同级），避免被 Cesium 清空 -->
  <div style="width:100%;height:100%;position:relative">
    <div id="cesium-container" style="width:100%;height:100%"></div>
    <div ref="overlayContainer" class="vehicle-overlay-container"></div>

    <!-- 车辆信息弹窗 -->
    <div v-if="popupVehicle" ref="vehiclePopupEl" class="vehicle-popup" @click.stop>
      <div class="popup-header">
        <span class="popup-plate">{{ popupVehicle.vehicle.plateNumber }}</span>
        <span class="popup-badge" :class="popupVehicle.vehicle.status === 'online' ? 'badge-online' : 'badge-offline'">
          {{ popupVehicle.vehicle.status === 'online' ? '在线' : '离线' }}
        </span>
        <button class="popup-close" @click="selectedVehicleId = null">&times;</button>
      </div>
      <div class="popup-body">
        <div class="popup-row">
          <span class="popup-label">载荷</span>
          <span :style="{ color: popupVehicle.vehicle.loadStatus === 'loaded' ? '#ff9800' : '#8bc34a' }">
            {{ popupVehicle.vehicle.loadStatus === 'loaded' ? '满载' : '空载' }}
          </span>
        </div>
        <div class="popup-row">
          <span class="popup-label">速度</span>
          <span>{{ popupVehicle.vehicle.currentSpeed.toFixed(1) }} km/h</span>
        </div>
        <div class="popup-row">
          <span class="popup-label">航向</span>
          <span>{{ popupVehicle.vehicle.currentHeading.toFixed(1) }}°</span>
        </div>
      </div>
      <div v-if="popupVehicle.task" class="popup-task">
        <div class="popup-task-header">
          <span class="popup-task-title">任务 #{{ popupVehicle.task.id }}</span>
          <span class="popup-task-badge" :class="'task-badge-' + popupVehicle.task.status">
            {{ popupVehicle.task.status === 'assigned' ? '已派发' : '执行中' }}
          </span>
        </div>
        <div class="popup-row">
          <span class="popup-label">目的地</span>
          <span>{{ popupVehicle.task.destinationName || '节点' + popupVehicle.task.destinationNodeId }}</span>
        </div>
        <div v-if="popupVehicle.task.routeDistance" class="popup-row">
          <span class="popup-label">距离</span>
          <span>{{ (popupVehicle.task.routeDistance / 1000).toFixed(1) }} km</span>
        </div>
      </div>
      <div v-else class="popup-no-task">暂无活跃任务</div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { onMounted, onUnmounted, ref, watch, computed } from 'vue'
import type { Vehicle, RoadEdge, RouteResult, VehiclePositionHistory } from '../types'
import { vehiclesApi, roadsApi } from '../api'
import { useVehicleStore } from '../stores/useVehicleStore'
import { getOrientationForVehicle } from '../utils/vehicleOrientation'
import {
  startAnimator, stopAnimator, startAnimation, setInitialPosition,
  getCurrentPosition
} from '../composables/useVehicleAnimator'

const TRUCK_MODEL_URI = '/models/cesium_milk_truck.glb'
const TRUCK_MODEL_SCALE = 8

let _statusColors: Record<string, any> | null = null
function getStatusColors(): Record<string, any> {
  if (!_statusColors) {
    const C = (window as any).Cesium
    _statusColors = {
      offline: C.Color.fromCssColorString('#9e9e9e').withAlpha(0.85),
      empty: C.Color.fromCssColorString('#8bc34a').withAlpha(0.85),
      loaded: C.Color.fromCssColorString('#ff9800').withAlpha(0.85),
      alert: C.Color.fromCssColorString('#f44336').withAlpha(0.85),
    }
  }
  return _statusColors
}

const emit = defineEmits<{
  (e: 'viewerReady', viewer: any): void
  (e: 'nodeClicked', node: any): void
}>()

const viewer = ref<any>(null)
const overlayContainer = ref<HTMLElement | null>(null)
const vehicleEntities = new Map<number, any>()
const roadEntities: any[] = []
const routeEntities: any[] = []
const trackEntities: any[] = []
let trackPointEntity: any = null
const bubbleEntities: any[] = []
const store = useVehicleStore()

// 车辆弹窗状态
const selectedVehicleId = ref<number | null>(null)
const vehiclePopupEl = ref<HTMLElement | null>(null)

const popupVehicle = computed(() => {
  if (!selectedVehicleId.value) return null
  const v = store.vehicles.get(selectedVehicleId.value)
  if (!v) return null
  const task = store.getActiveTaskForVehicle(v.id)
  return { vehicle: v, task }
})

// HTML overlay 元素管理
const overlayElements = new Map<number, HTMLElement>()

onMounted(async () => {
  const C = (window as any).Cesium

  getStatusColors() // 预初始化颜色缓存

  // 尝试加载 Cesium World Terrain（真实地形高程）
  try {
    const terrainProvider = await C.createWorldTerrainAsync()
    C.Ion.defaultAccessToken = undefined // 使用默认 token
    viewer.value = new C.Viewer('cesium-container', {
      imageryProvider: new C.OpenStreetMapImageryProvider({
        url: 'https://tile.openstreetmap.org/'
      }),
      terrainProvider: terrainProvider,
      baseLayerPicker: false,
      geocoder: false,
      homeButton: true,
      sceneModePicker: true,
      navigationHelpButton: false,
      animation: false,
      timeline: false,
      fullscreenButton: true,
      infoBox: false,
      selectionIndicator: true
    })
  } catch {
    // 无 Ion token 时回退：使用椭球体地形 + 高程放大，让路网高差可见
    viewer.value = new C.Viewer('cesium-container', {
      imageryProvider: new C.OpenStreetMapImageryProvider({
        url: 'https://tile.openstreetmap.org/'
      }),
      baseLayerPicker: false,
      geocoder: false,
      homeButton: true,
      sceneModePicker: true,
      navigationHelpButton: false,
      animation: false,
      timeline: false,
      fullscreenButton: true,
      infoBox: false,
      selectionIndicator: true
    })
    // 注意：不设置 verticalExaggeration，否则 3D 模型也会被纵向拉伸变形
  }

  // 飞到矿区 — 使用更倾斜的视角以突出 3D 效果
  viewer.value.camera.flyTo({
    destination: C.Cartesian3.fromDegrees(109.85, 40.65, 3500),
    orientation: { heading: C.Math.toRadians(30), pitch: C.Math.toRadians(-45), roll: 0 },
    duration: 2
  })

  // 启动动画循环
  startAnimator()

  // 注册 postRender 以更新 HTML overlay 位置
  viewer.value.scene.postRender.addEventListener(updateOverlayPositions)

  // 加载路网
  await loadRoads()
  // 加载车辆
  await loadVehicles()

  // 点击车辆弹出信息卡片
  viewer.value.selectedEntityChanged.addEventListener((entity: any) => {
    if (entity?.properties?.type?.getValue() === 'vehicle') {
      selectedVehicleId.value = entity.properties.vehicleId.getValue()
    } else {
      selectedVehicleId.value = null
    }
  })

  // 启用地形深度检测，使 3D 道路正确遮挡
  viewer.value.scene.globe.depthTestAgainstTerrain = true

  emit('viewerReady', viewer.value)
})

onUnmounted(() => {
  stopAnimator()
  viewer.value?.scene.postRender.removeEventListener(updateOverlayPositions)
})

// ======== 监听 Store 变化，更新 HTML overlay 卡片 ========

watch(() => store.taskCards, (cards) => {
  updateTaskOverlays(cards)
}, { deep: true })

// 监听气泡
watch(() => store.bubbles, (newBubbles) => {
  renderBubbles(newBubbles)
}, { deep: true })

// ======== 数据加载 ========

async function loadRoads() {
  const C = (window as any).Cesium
  try {
    const roads: RoadEdge[] = await roadsApi.getAll()
    roads.forEach(road => {
      if (!road.geomGeoJson) return
      const geojson = JSON.parse(road.geomGeoJson)
      const coords = geojson.coordinates
      // 3D 坐标: [lng, lat, elevation]，高程直接用于渲染
      const positions = coords.map((c: number[]) => C.Cartesian3.fromDegrees(c[0], c[1], c[2] || 0))

      const colors: Record<string, any> = {
        main_haul: C.Color.WHITE,
        ramp: C.Color.YELLOW,
        service: C.Color.GRAY,
        access: C.Color.GREEN
      }

      const widths: Record<string, number> = {
        main_haul: 5, ramp: 4, service: 2, access: 3
      }

      const entity = viewer.value.entities.add({
        polyline: {
          positions: positions,
          width: widths[road.roadType] || 3,
          material: road.status === 'closed'
            ? new C.PolylineDashMaterialProperty({ color: C.Color.RED, dashLength: 10 })
            : colors[road.roadType] || C.Color.WHITE
        },
        properties: { type: 'road', roadId: road.id, roadType: road.roadType, status: road.status },
        description: `<b>${road.roadName || '未命名道路'}</b><br/>
          类型: ${road.roadType}<br/>
          状态: ${road.status}<br/>
          ID: ${road.id}`
      })
      roadEntities.push(entity)
    })
  } catch (e) {
    console.error('加载路网失败:', e)
  }
}

async function loadVehicles() {
  try {
    const vehicles: Vehicle[] = await vehiclesApi.getAll()
    vehicles.forEach(v => {
      store.setVehicle(v)
      if (v.currentLat != null && v.currentLng != null) {
        // 设置初始位置，确保动画器知道车辆的起始位置（含高程）
        setInitialPosition(v.id, v.currentLng, v.currentLat, v.currentHeading, v.currentElevation || 0)
      }
      updateVehicleEntity(v)
    })
  } catch (e) {
    console.error('加载车辆失败:', e)
  }
}

// ======== 车辆 Entity 管理（核心改造） ========

function computeStatusKey(status: string, loadStatus?: string): string {
  return status === 'offline' ? 'offline' : loadStatus === 'loaded' ? 'loaded' : 'empty'
}

function updateVehicleEntity(v: Vehicle) {
  const C = (window as any).Cesium
  if (v.currentLat == null || v.currentLng == null) return

  const statusKey = computeStatusKey(v.status, v.loadStatus)

  if (vehicleEntities.has(v.id)) {
    const entity = vehicleEntities.get(v.id)

    // Bug 3 修复：使用动画器的 lastKnownPositions 作为 from 位置
    // 不再依赖 v.currentLng/Lat（已被 store 更新为新值）
    getCurrentPosition(v.id)

    startAnimation(
      v.id,
      0, 0, 0,  // from 值不再使用（动画器内部会用 lastKnownPositions）
      v.currentLng, v.currentLat, v.currentHeading,
      v.currentElevation || 0  // toElev
    )

    // 更新模型颜色和混合比例（状态着色）
    if (entity.model) {
      entity.model.color = getStatusColors()[statusKey] || (window as any).Cesium.Color.WHITE
      entity.model.colorBlendAmount = statusKey === 'offline' ? 0.8 : 0.5
    }
    entity.description = formatVehicleDesc(v)
  } else {
    // 首次创建：使用 CallbackProperty 驱动位置和朝向
    const entity = viewer.value.entities.add({
      position: new C.CallbackProperty(() => {
        const anim = getCurrentPosition(v.id)
        if (anim) return C.Cartesian3.fromDegrees(anim.lng, anim.lat, anim.elev)
        return C.Cartesian3.fromDegrees(v.currentLng!, v.currentLat!, v.currentElevation || 0)
      }, false),
      orientation: new C.CallbackProperty(() => {
        return getOrientationForVehicle(v.id)
      }, false),
      model: {
        uri: TRUCK_MODEL_URI,
        scale: TRUCK_MODEL_SCALE,
        minimumPixelSize: 0,
        color: getStatusColors()[statusKey] || C.Color.WHITE,
        colorBlendMode: C.ColorBlendMode.MIX,
        colorBlendAmount: statusKey === 'offline' ? 0.8 : 0.5,
        silhouetteColor: C.Color.BLACK,
        silhouetteSize: 1,
        heightReference: C.HeightReference.NONE,
        shadows: C.ShadowMode.DISABLED,
        runAnimations: false,
      },
      label: {
        text: new C.CallbackProperty(() => {
          const vehicle = store.vehicles.get(v.id)
          if (!vehicle) return ''
          const task = store.getActiveTaskForVehicle(v.id)
          const loadText = vehicle.loadStatus === 'loaded' ? '满载' : '空载'
          if (task) {
            const statusMap: Record<string, string> = { assigned: '已派发', in_progress: '执行中' }
            const dest = task.destinationName || '节点' + task.destinationNodeId
            return vehicle.plateNumber + '\n' + loadText + ' · ' + (statusMap[task.status] || task.status) + ' → ' + dest
          }
          const statusText = vehicle.status === 'offline' ? '离线' : '空闲'
          return vehicle.plateNumber + '\n' + loadText + ' · ' + statusText
        }, false),
        font: '11px sans-serif',
        scale: 1.0,
        sizeInMeters: false,
        style: C.LabelStyle.FILL_AND_OUTLINE,
        outlineWidth: 2,
        showBackground: true,
        backgroundColor: new C.Color(0.08, 0.10, 0.14, 0.85),
        backgroundPadding: new C.Cartesian2(8, 4),
        verticalOrigin: C.VerticalOrigin.BOTTOM,
        pixelOffset: new C.Cartesian2(0, -24),
        fillColor: C.Color.WHITE,
        outlineColor: C.Color.BLACK,
      },
      properties: { type: 'vehicle', vehicleId: v.id },
      description: formatVehicleDesc(v)
    })
    vehicleEntities.set(v.id, entity)
  }
}

// 更新车辆状态（来自 VehicleStatusUpdated 事件）
function updateVehicleStatus(data: { vehicleId: number; status: string; loadStatus?: string; plateNumber?: string }) {
  const v = store.vehicles.get(data.vehicleId)
  if (!v) return

  const entity = vehicleEntities.get(data.vehicleId)
  if (entity) {
    const statusKey = computeStatusKey(data.status, data.loadStatus)
    if (entity.model) {
      entity.model.color = getStatusColors()[statusKey] || (window as any).Cesium.Color.WHITE
      entity.model.colorBlendAmount = statusKey === 'offline' ? 0.8 : 0.5
    }
    entity.description = formatVehicleDesc(v)
  }
}

function formatVehicleDesc(v: Vehicle) {
  const task = store.getActiveTaskForVehicle(v.id)
  let desc = `<b>${v.plateNumber}</b><br/>
    类型: ${v.vehicleType}<br/>
    状态: ${v.status}<br/>
    载荷: ${v.loadStatus}<br/>
    速度: ${v.currentSpeed.toFixed(1)} km/h<br/>
    航向: ${v.currentHeading.toFixed(1)}°`
  if (task) {
    desc += `<br/><hr/>
    <b>当前任务 #${task.id}</b><br/>
    目的地: ${task.destinationName || '节点' + task.destinationNodeId}<br/>
    状态: ${task.status}<br/>
    距离: ${task.routeDistance?.toFixed(1) || '-'} m`
  }
  return desc
}

// ======== HTML Overlay 任务信息卡片 ========

function updateTaskOverlays(cards: any[]) {
  if (!overlayContainer.value || !viewer.value) return

  const visibleCards = cards
  const visibleIds = new Set(visibleCards.map((c: any) => c.vehicleId))

  for (const [vehicleId, el] of overlayElements) {
    if (!visibleIds.has(vehicleId)) {
      el.remove()
      overlayElements.delete(vehicleId)
    }
  }

  for (const card of visibleCards) {
    let el = overlayElements.get(card.vehicleId)
    if (!el) {
      el = document.createElement('div')
      el.className = 'vehicle-task-card'
      overlayContainer.value.appendChild(el)
      overlayElements.set(card.vehicleId, el)
    }

    const statusText = card.status === 'assigned' ? '已派发' : '执行中'
    const statusClass = card.status === 'assigned' ? 'card-status-assigned' : 'card-status-progress'
    el.innerHTML = `
      <div class="card-header">
        <span class="card-plate">${card.plateNumber}</span>
        <span class="card-status ${statusClass}">${statusText}</span>
      </div>
      <div class="card-dest">\u2192 ${card.destinationName}</div>
      ${card.routeDistance ? `<div class="card-dist">${(card.routeDistance / 1000).toFixed(1)} km</div>` : ''}
    `
  }
}

function updateOverlayPositions() {
  const C = (window as any).Cesium
  if (!viewer.value) return

  for (const [vehicleId, el] of overlayElements) {
    const entity = vehicleEntities.get(vehicleId)
    if (!entity) continue

    const pos = entity.position.getValue(viewer.value.clock.currentTime)
    if (!pos) { el.style.display = 'none'; continue }

    const canvasPos = C.SceneTransforms.wgs84ToWindowCoordinates(viewer.value.scene, pos)
    if (!canvasPos) { el.style.display = 'none'; continue }

    el.style.display = 'block'
    el.style.left = (canvasPos.x - 60) + 'px'
    el.style.top = (canvasPos.y - 70) + 'px'
  }

  // 更新弹窗位置
  if (selectedVehicleId.value && vehiclePopupEl.value) {
    const entity = vehicleEntities.get(selectedVehicleId.value)
    if (entity) {
      const pos = entity.position.getValue(viewer.value.clock.currentTime)
      if (pos) {
        const canvasPos = C.SceneTransforms.wgs84ToWindowCoordinates(viewer.value.scene, pos)
        if (canvasPos) {
          vehiclePopupEl.value.style.display = 'block'
          vehiclePopupEl.value.style.left = (canvasPos.x + 24) + 'px'
          vehiclePopupEl.value.style.top = (canvasPos.y - 120) + 'px'
          return
        }
      }
    }
    vehiclePopupEl.value.style.display = 'none'
  }
}

// ======== 状态气泡提示 ========

function renderBubbles(bubbles: any[]) {
  const C = (window as any).Cesium

  bubbleEntities.forEach(e => viewer.value.entities.remove(e))
  bubbleEntities.length = 0

  for (const bubble of bubbles) {
    if (bubble.lng == null || bubble.lat == null) continue
    const statusMap: Record<string, string> = {
      assigned: '已派发', in_progress: '开始执行',
      completed: '已完成', cancelled: '已取消'
    }
    const text = `${bubble.vehiclePlate} ${statusMap[bubble.newStatus] || bubble.newStatus}`

    const entity = viewer.value.entities.add({
      position: C.Cartesian3.fromDegrees(bubble.lng, bubble.lat),
      label: {
        text: text,
        font: '14px sans-serif',
        fillColor: C.Color.WHITE,
        outlineColor: C.Color.BLACK,
        outlineWidth: 2,
        style: C.LabelStyle.FILL_AND_OUTLINE,
        verticalOrigin: C.VerticalOrigin.BOTTOM,
        pixelOffset: new C.Cartesian2(0, -40),
        scaleByDistance: new C.NearFarScalar(500, 1.0, 3000, 0.4),
        translucencyByDistance: new C.NearFarScalar(500, 1.0, 8000, 0.0),
      },
      properties: { type: 'bubble', bubbleId: bubble.id }
    })
    bubbleEntities.push(entity)
  }
}

// ======== 路线展示 ========

function showRoute(route: RouteResult) {
  const C = (window as any).Cesium
  clearRoute()
  if (route.polyline.length < 2) return

  // Bug 2 修复：将路线坐标构建为完整路径
  // route.polyline 格式为 [[lat, lng, elevation], ...]
  const positions = route.polyline.map((p: number[]) => C.Cartesian3.fromDegrees(p[1], p[0], p[2] || 0))

  const entity = viewer.value.entities.add({
    polyline: {
      positions: positions,
      width: 8,
      material: new C.PolylineGlowMaterialProperty({ color: C.Color.CYAN, glowPower: 0.3 })
    }
  })
  routeEntities.push(entity)

  // 起点（路线第一个点）
  const start = route.polyline[0]
  routeEntities.push(viewer.value.entities.add({
    position: C.Cartesian3.fromDegrees(start[1], start[0], start[2] || 0),
    point: { pixelSize: 16, color: C.Color.LIME }
  }))

  // 终点
  const end = route.polyline[route.polyline.length - 1]
  routeEntities.push(viewer.value.entities.add({
    position: C.Cartesian3.fromDegrees(end[1], end[0], end[2] || 0),
    point: { pixelSize: 16, color: C.Color.RED }
  }))
}

/**
 * Bug 2 修复：展示从车辆当前位置到路线起点的连线
 * 将车辆 GPS 位置作为路线前置段，补足路口到车辆之间的间隙
 */
function showRouteFromVehicle(vehicleId: number, route: RouteResult) {
  const C = (window as any).Cesium
  clearRoute()
  if (route.polyline.length < 2) return

  const v = store.vehicles.get(vehicleId)
  if (!v || v.currentLat == null || v.currentLng == null) {
    showRoute(route)
    return
  }

  // 构建完整路线：车辆当前位置 → 路线起点 → ... → 终点
  const allPositions: any[] = []
  const vehicleElev = v.currentElevation || 0

  // 第一段：车辆当前位置到路线第一个点
  allPositions.push(C.Cartesian3.fromDegrees(v.currentLng, v.currentLat, vehicleElev))

  // 路线的所有点
  route.polyline.forEach((p: number[]) => {
    allPositions.push(C.Cartesian3.fromDegrees(p[1], p[0], p[2] || 0))
  })

  // 画主路线（包含车辆位置到第一个路口）
  const entity = viewer.value.entities.add({
    polyline: {
      positions: allPositions,
      width: 8,
      material: new C.PolylineGlowMaterialProperty({ color: C.Color.CYAN, glowPower: 0.3 })
    }
  })
  routeEntities.push(entity)

  // 车辆位置标记（绿色起点）
  routeEntities.push(viewer.value.entities.add({
    position: C.Cartesian3.fromDegrees(v.currentLng, v.currentLat, vehicleElev),
    point: { pixelSize: 16, color: C.Color.LIME }
  }))

  // 终点标记（红色）
  const end = route.polyline[route.polyline.length - 1]
  routeEntities.push(viewer.value.entities.add({
    position: C.Cartesian3.fromDegrees(end[1], end[0], end[2] || 0),
    point: { pixelSize: 16, color: C.Color.RED }
  }))
}

function clearRoute() {
  routeEntities.forEach(e => viewer.value.entities.remove(e))
  routeEntities.length = 0
}

function showTrack(positions: VehiclePositionHistory[]) {
  const C = (window as any).Cesium
  clearTrack()
  if (positions.length < 2) return

  const coords = positions.map(p => C.Cartesian3.fromDegrees(p.lng, p.lat, p.elevation || 0))
  const elevBase = 5

  // 轨迹折线
  trackEntities.push(viewer.value.entities.add({
    polyline: {
      positions: coords,
      width: 6,
      material: new C.PolylineGlowMaterialProperty({ color: C.Color.fromCssColorString('#ffeb3b').withAlpha(0.9), glowPower: 0.2 }),
      clampToGround: false,
    }
  }))

  // 起点（绿色）
  const s = positions[0]
  trackEntities.push(viewer.value.entities.add({
    position: C.Cartesian3.fromDegrees(s.lng, s.lat, (s.elevation || 0) + elevBase),
    point: { pixelSize: 14, color: C.Color.LIME, outlineColor: C.Color.WHITE, outlineWidth: 2 },
    label: { text: '起点', font: '12px sans-serif', fillColor: C.Color.WHITE, style: C.LabelStyle.FILL_AND_OUTLINE, outlineWidth: 2, verticalOrigin: C.VerticalOrigin.BOTTOM, pixelOffset: new C.Cartesian2(0, -18) }
  }))

  // 终点（红色）
  const e = positions[positions.length - 1]
  trackEntities.push(viewer.value.entities.add({
    position: C.Cartesian3.fromDegrees(e.lng, e.lat, (e.elevation || 0) + elevBase),
    point: { pixelSize: 14, color: C.Color.RED, outlineColor: C.Color.WHITE, outlineWidth: 2 },
    label: { text: '终点', font: '12px sans-serif', fillColor: C.Color.WHITE, style: C.LabelStyle.FILL_AND_OUTLINE, outlineWidth: 2, verticalOrigin: C.VerticalOrigin.BOTTOM, pixelOffset: new C.Cartesian2(0, -18) }
  }))

  // 回放移动标记
  trackPointEntity = viewer.value.entities.add({
    position: C.Cartesian3.fromDegrees(s.lng, s.lat, (s.elevation || 0) + elevBase),
    point: { pixelSize: 18, color: C.Color.CYAN, outlineColor: C.Color.WHITE, outlineWidth: 3 }
  })

  // 飞到轨迹范围
  viewer.value.camera.flyToBoundingSphere(C.BoundingSphere.fromPoints(coords), { duration: 1 })
}

function updateTrackPoint(lat: number, lng: number, elevation?: number) {
  if (!trackPointEntity || !viewer.value) return
  const C = (window as any).Cesium
  trackPointEntity.position = C.Cartesian3.fromDegrees(lng, lat, (elevation || 0) + 5)
}

function clearTrack() {
  trackEntities.forEach(e => viewer.value.entities.remove(e))
  trackEntities.length = 0
  if (trackPointEntity) {
    viewer.value.entities.remove(trackPointEntity)
    trackPointEntity = null
  }
}

function refreshRoads() {
  roadEntities.forEach(e => viewer.value.entities.remove(e))
  roadEntities.length = 0
  loadRoads()
}

defineExpose({
  updateVehicleEntity, updateVehicleStatus,
  showRoute, showRouteFromVehicle, clearRoute, refreshRoads, viewer,
  showTrack, updateTrackPoint, clearTrack
})
</script>

<style scoped>
.vehicle-overlay-container {
  position: absolute;
  top: 0; left: 0;
  width: 100%; height: 100%;
  pointer-events: none;
  z-index: 5;
}

.vehicle-task-card {
  position: absolute;
  background: rgba(20, 25, 35, 0.92);
  border: 1px solid rgba(79, 195, 247, 0.5);
  border-radius: 6px;
  padding: 6px 10px;
  min-width: 120px;
  pointer-events: none;
  transition: opacity 0.3s;
}

.vehicle-task-card .card-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 6px;
  margin-bottom: 3px;
}

.vehicle-task-card .card-plate {
  font-size: 12px;
  font-weight: bold;
  color: #4fc3f7;
}

.vehicle-task-card .card-status {
  font-size: 10px;
  padding: 1px 5px;
  border-radius: 3px;
  color: #fff;
}

.card-status-assigned { background: #1565c0; }
.card-status-progress { background: #e65100; }

.vehicle-task-card .card-dest {
  font-size: 11px;
  color: #ccc;
}

.vehicle-task-card .card-dist {
  font-size: 10px;
  color: #888;
  margin-top: 2px;
}

/* ======== 车辆信息弹窗 ======== */
.vehicle-popup {
  position: absolute;
  width: 260px;
  background: rgba(14, 18, 28, 0.96);
  border: 1px solid rgba(79, 195, 247, 0.4);
  border-radius: 10px;
  pointer-events: auto;
  z-index: 10;
  box-shadow: 0 4px 24px rgba(0, 0, 0, 0.6);
  overflow: hidden;
  font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', sans-serif;
}
.popup-header {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 10px 14px;
  background: linear-gradient(135deg, rgba(79, 195, 247, 0.15), rgba(79, 195, 247, 0.05));
  border-bottom: 1px solid rgba(79, 195, 247, 0.2);
}
.popup-plate {
  font-size: 14px;
  font-weight: 700;
  color: #e0f7fa;
  flex: 1;
}
.popup-badge {
  font-size: 10px;
  padding: 2px 8px;
  border-radius: 10px;
  color: #fff;
}
.badge-online { background: #2e7d32; }
.badge-offline { background: #616161; }
.popup-close {
  background: none;
  border: none;
  color: #78909c;
  font-size: 18px;
  cursor: pointer;
  padding: 0 2px;
  line-height: 1;
}
.popup-close:hover { color: #fff; }
.popup-body {
  padding: 10px 14px;
}
.popup-row {
  display: flex;
  justify-content: space-between;
  align-items: center;
  padding: 4px 0;
  color: #cfd8dc;
  font-size: 12px;
}
.popup-label {
  color: #78909c;
  font-size: 11px;
}
.popup-task {
  margin: 0 10px 10px;
  padding: 8px 10px;
  background: rgba(255, 152, 0, 0.08);
  border: 1px solid rgba(255, 152, 0, 0.25);
  border-radius: 6px;
}
.popup-task-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  margin-bottom: 6px;
}
.popup-task-title {
  font-size: 12px;
  font-weight: 600;
  color: #ffcc80;
}
.popup-task-badge {
  font-size: 10px;
  padding: 2px 6px;
  border-radius: 3px;
  color: #fff;
}
.task-badge-assigned { background: #1565c0; }
.task-badge-in_progress { background: #e65100; }
.popup-no-task {
  padding: 8px 14px 12px;
  color: #546e7a;
  font-size: 12px;
  text-align: center;
}
</style>
