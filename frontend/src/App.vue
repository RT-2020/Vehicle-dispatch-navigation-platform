<script setup lang="ts">
import { ref, onMounted } from 'vue'
import CesiumMap from './components/CesiumMap.vue'
import DispatchPanel from './components/DispatchPanel.vue'
import AlertList from './components/AlertList.vue'
import HistoryTrackPanel from './components/HistoryTrackPanel.vue'
import { useSignalR } from './composables/useSignalR'
import { useVehicleStore } from './stores/useVehicleStore'
import { alertsApi } from './api'
import type { DeviationAlert } from './types'

const cesiumMap = ref<any>(null)
const viewerReady = ref(false)
const alerts = ref<DeviationAlert[]>([])
const store = useVehicleStore()
const signalR = useSignalR()

onMounted(async () => {
  // 初始化 Store（从 API 获取完整车辆数据）
  await store.initFromApi()

  await signalR.start()

  // ======== SignalR 事件处理 ========

  signalR.on('VehiclePositionUpdated', (data: any) => {
    // 写入 Pinia Store
    store.updatePosition(data)

    // 用 Store 中完整的车辆数据更新 Cesium entity
    const v = store.vehicles.get(data.vehicleId)
    if (v && cesiumMap.value) {
      cesiumMap.value.updateVehicleEntity(v)
    }
  })

  signalR.on('VehicleStatusUpdated', (data: any) => {
    // 更新 Store
    const oldTask = store.getActiveTaskForVehicle(data.vehicleId)
    const v = store.vehicles.get(data.vehicleId)

    store.updateStatus(data)

    // 更新 Cesium 视觉
    if (cesiumMap.value) {
      cesiumMap.value.updateVehicleStatus(data)
    }

    // 任务状态变化时显示气泡提示
    if (v && data.taskStatus) {
      store.addBubble({
        vehicleId: data.vehicleId,
        vehiclePlate: v.plateNumber,
        oldStatus: oldTask?.status || 'none',
        newStatus: data.taskStatus,
        lng: v.currentLng || 0,
        lat: v.currentLat || 0,
      })
    }

    // 刷新任务列表
    store.refreshTasks()
  })

  signalR.on('DeviationAlert', (data: any) => {
    alerts.value.unshift(data as DeviationAlert)
    if (alerts.value.length > 20) alerts.value.pop()
  })

  signalR.on('RoadUpdated', () => {
    cesiumMap.value?.refreshRoads()
  })

  // 派发任务创建通知
  signalR.on('DispatchCreated', (data: any) => {
    store.refreshTasks()
    const v = store.vehicles.get(data.vehicleId)
    if (v && v.currentLng && v.currentLat) {
      store.addBubble({
        vehicleId: data.vehicleId,
        vehiclePlate: v.plateNumber,
        oldStatus: 'none',
        newStatus: 'assigned',
        lng: v.currentLng,
        lat: v.currentLat,
      })
    }
  })

  // 派发任务状态变更（in_progress / completed / cancelled）
  signalR.on('DispatchStatusChanged', (data: any) => {
    store.updateTaskStatus(data.id, data.status)
    const v = store.vehicles.get(data.vehicleId)
    if (v && v.currentLng && v.currentLat) {
      store.addBubble({
        vehicleId: data.vehicleId,
        vehiclePlate: v.plateNumber,
        oldStatus: 'assigned',
        newStatus: data.status,
        lng: v.currentLng,
        lat: v.currentLat,
      })
    }
  })

  // 加载历史告警
  try {
    alerts.value = await alertsApi.getAll(false)
  } catch {}
})

function onViewerReady(_v: any) {
  viewerReady.value = true
}

function flyToAlert(a: DeviationAlert) {
  if (a.lat && a.lng && cesiumMap.value?.viewer) {
    const C = (window as any).Cesium
    cesiumMap.value.viewer.camera.flyTo({
      destination: C.Cartesian3.fromDegrees(a.lng, a.lat, 1800),
      orientation: { heading: 0, pitch: C.Math.toRadians(-45), roll: 0 },
      duration: 1
    })
  }
}
</script>

<template>
  <div style="width:100%;height:100%;position:relative">
    <CesiumMap ref="cesiumMap" @viewerReady="onViewerReady" />
    <DispatchPanel v-if="viewerReady" :cesiumMap="cesiumMap" />
    <HistoryTrackPanel v-if="viewerReady" :cesiumMap="cesiumMap" />
    <AlertList :alerts="alerts" @flyTo="flyToAlert" />
  </div>
</template>

<style>
#cesiumContainer { width: 100%; height: 100%; }
</style>
