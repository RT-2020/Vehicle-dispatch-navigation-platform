/**
 * 车辆与任务状态 Store（Pinia）
 * 作为前端唯一状态源
 */

import { defineStore } from 'pinia'
import { ref, computed } from 'vue'
import type { Vehicle, DispatchTask, StatusBubble, TaskCardInfo } from '../types'
import { vehiclesApi, dispatchApi } from '../api'

export const useVehicleStore = defineStore('vehicle', () => {
  // ===== State =====
  const vehicles = ref<Map<number, Vehicle>>(new Map())
  const activeTasks = ref<DispatchTask[]>([])
  const bubbles = ref<StatusBubble[]>([])

  // ===== Getters =====
  const vehicleList = computed(() => Array.from(vehicles.value.values()))

  // 获取执行中任务的卡片信息
  const taskCards = computed<TaskCardInfo[]>(() => {
    return activeTasks.value
      .filter(t => t.status === 'assigned' || t.status === 'in_progress')
      .map(t => ({
        taskId: t.id,
        vehicleId: t.vehicleId,
        plateNumber: t.vehiclePlate || `车${t.vehicleId}`,
        destinationName: t.destinationName || `节点${t.destinationNodeId}`,
        status: t.status,
        routeDistance: t.routeDistance,
      }))
  })

  // 获取指定车辆的活跃任务
  function getActiveTaskForVehicle(vehicleId: number): DispatchTask | undefined {
    return activeTasks.value.find(t => t.vehicleId === vehicleId && (t.status === 'assigned' || t.status === 'in_progress'))
  }

  // ===== Actions =====

  /** 从 API 初始化车辆列表 */
  async function initFromApi() {
    try {
      const list: Vehicle[] = await vehiclesApi.getAll()
      const map = new Map<number, Vehicle>()
      list.forEach(v => map.set(v.id, v))
      vehicles.value = map
    } catch (e) {
      console.error('Store: 初始化车辆数据失败', e)
    }
  }

  /** SignalR 位置更新 —— merge 到 vehicles Map */
  function updatePosition(data: {
    vehicleId: number; lat: number; lng: number
    elevation?: number; speed: number; heading: number; timestamp: string
  }) {
    const v = vehicles.value.get(data.vehicleId)
    if (!v) return // Store 中不存在则忽略（未初始化完成）
    v.currentLat = data.lat
    v.currentLng = data.lng
    v.currentElevation = data.elevation ?? v.currentElevation ?? 0
    v.currentSpeed = data.speed
    v.currentHeading = data.heading
    v.lastPositionTime = data.timestamp
    v.status = 'online'
    // 触发响应式更新
    vehicles.value = new Map(vehicles.value)
  }

  /** SignalR 状态更新 */
  function updateStatus(data: {
    vehicleId: number; status: string; loadStatus?: string
    plateNumber?: string
  }) {
    const v = vehicles.value.get(data.vehicleId)
    if (!v) return
    if (data.status === 'online' || data.status === 'offline') {
      v.status = data.status
    }
    if (data.loadStatus) {
      v.loadStatus = data.loadStatus as 'empty' | 'loaded'
    }
    vehicles.value = new Map(vehicles.value)
  }

  /** 添加状态气泡 */
  function addBubble(bubble: Omit<StatusBubble, 'id' | 'timestamp'>) {
    const id = `bubble-${Date.now()}-${Math.random().toString(36).slice(2, 6)}`
    const full: StatusBubble = { ...bubble, id, timestamp: Date.now() }
    bubbles.value.push(full)
    // 5 秒后自动移除
    setTimeout(() => {
      bubbles.value = bubbles.value.filter(b => b.id !== id)
    }, 5000)
  }

  /** 刷新任务列表 */
  async function refreshTasks() {
    try {
      activeTasks.value = await dispatchApi.getAll()
    } catch (e) {
      console.error('Store: 刷新任务失败', e)
    }
  }

  /** 直接更新单个任务状态（来自 SignalR 推送，无需 HTTP 请求） */
  function updateTaskStatus(dispatchId: number, status: DispatchTask['status']) {
    const task = activeTasks.value.find(t => t.id === dispatchId)
    if (task) {
      task.status = status
      if (status === 'completed' || status === 'cancelled') {
        task.completedAt = new Date().toISOString()
      }
      // 触发响应式更新
      activeTasks.value = [...activeTasks.value]
    } else {
      // 任务不在列表中，从 API 拉取
      refreshTasks()
    }
  }

  /** 更新单个车辆（用于地图初始化加载） */
  function setVehicle(v: Vehicle) {
    vehicles.value.set(v.id, v)
  }

  return {
    vehicles, activeTasks, bubbles, vehicleList, taskCards,
    getActiveTaskForVehicle,
    initFromApi, updatePosition, updateStatus,
    addBubble, refreshTasks, updateTaskStatus, setVehicle
  }
})
