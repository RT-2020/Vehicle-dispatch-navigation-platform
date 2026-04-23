// 矿区车辆调度导航平台 - TypeScript 类型定义

export interface Vehicle {
  id: number
  plateNumber: string
  vehicleType: string
  loadStatus: 'empty' | 'loaded'
  currentLat: number | null
  currentLng: number | null
  currentElevation: number
  currentSpeed: number
  currentHeading: number
  status: 'online' | 'offline'
  lastPositionTime: string | null
}

export interface RoadEdge {
  id: number
  source: number
  target: number
  roadName: string | null
  roadType: string
  costEmpty: number
  costLoaded: number
  reverseCostEmpty: number
  reverseCostLoaded: number
  maxWeight: number | null
  status: 'open' | 'closed'
  geomGeoJson: string | null
}

export interface RoadNode {
  id: number
  name: string | null
  nodeType: string
  geomGeoJson: string | null
  lat?: number | null
  lng?: number | null
  elevation?: number | null
}

export interface DispatchTask {
  id: number
  vehicleId: number
  vehiclePlate: string | null
  destinationNodeId: number
  destinationName: string | null
  routeDistance: number | null
  routeDuration: number | null
  status: 'assigned' | 'in_progress' | 'completed' | 'cancelled'
  assignedAt: string
  completedAt: string | null
}

export interface DeviationAlert {
  id: number
  vehicleId: number
  vehiclePlate: string | null
  dispatchTaskId: number | null
  deviationDistance: number
  threshold: number
  lat: number | null
  lng: number | null
  isResolved: boolean
  createdAt: string
}

export interface RouteResult {
  polyline: number[][]
  distance: number
  duration: number
  nodeIds: number[]
  edgeIds: number[]
}

// 动画插值中间状态
export interface VehicleAnimationState {
  vehicleId: number
  fromLng: number
  fromLat: number
  fromHeading: number
  fromElev: number
  toLng: number
  toLat: number
  toHeading: number
  toElev: number
  startTime: number
  duration: number
  currentLng: number
  currentLat: number
  currentHeading: number
  currentElev: number
}

// 地图上任务卡片的展示数据
export interface TaskCardInfo {
  taskId: number
  vehicleId: number
  plateNumber: string
  destinationName: string
  status: DispatchTask['status']
  routeDistance: number | null
}

// 状态气泡提示数据
export interface StatusBubble {
  id: string
  vehicleId: number
  vehiclePlate: string
  oldStatus: string
  newStatus: string
  lng: number
  lat: number
  timestamp: number
}

// Cesium 全局类型声明
declare const Cesium: any

// 车辆历史轨迹点
export interface VehiclePositionHistory {
  id: number
  vehicleId: number
  lat: number
  lng: number
  elevation: number | null
  speed: number | null
  heading: number | null
  seq: number
  recordedAt: string
}
