/**
 * 车辆3D模型朝向计算工具
 * 将 heading (度数) 转换为 Cesium Quaternion
 * 使用帧快照缓存保证 position/orientation 一致性
 */
import { getCurrentPosition } from '../composables/useVehicleAnimator'

// cesium_milk_truck.glb 默认朝向 +Y（东），heading 0=北需 270° 偏移
let modelHeadingOffset = 270

let _lastFrameTime = -1
const _snapshots = new Map<number, any>()

export function getOrientationForVehicle(vehicleId: number): any {
  const C = (window as any).Cesium
  const now = performance.now()

  if (now !== _lastFrameTime) {
    _snapshots.clear()
    _lastFrameTime = now
  }

  if (_snapshots.has(vehicleId)) {
    return _snapshots.get(vehicleId)!
  }

  const anim = getCurrentPosition(vehicleId)
  const lng = anim?.lng ?? 0
  const lat = anim?.lat ?? 0
  const elev = anim?.elev ?? 0
  const heading = anim?.heading ?? 0

  const position = C.Cartesian3.fromDegrees(lng, lat, elev)
  const headingRad = C.Math.toRadians(heading + modelHeadingOffset)
  const hpr = new C.HeadingPitchRoll(headingRad, 0, 0)
  const quat = C.Transforms.headingPitchRollQuaternion(position, hpr)

  _snapshots.set(vehicleId, quat)
  return quat
}

export function setModelHeadingOffset(degrees: number) {
  modelHeadingOffset = degrees
}

if (typeof window !== 'undefined' && import.meta.env.DEV) {
  (window as any).__setTruckOffset = setModelHeadingOffset
}
