/**
 * 车辆动画管理器
 * 使用 requestAnimationFrame 驱动平滑插值动画
 * 与 Cesium CallbackProperty 配合使用
 */

import type { VehicleAnimationState } from '../types'

const ANIMATION_DURATION = 4500 // ms，略小于 5s 上报间隔

// 全局动画状态（普通 Map，非 Vue reactive，避免响应式开销）
const animationStates = new Map<number, VehicleAnimationState>()

// 关键修复：记住每辆车最后已知的位置，即使动画结束后也保留
// 这样下次动画开始时可以从上次结束的位置开始，避免瞬移
const lastKnownPositions = new Map<number, { lng: number; lat: number; heading: number; elev: number }>()

let rafId: number | null = null

// 线性插值
function lerp(from: number, to: number, t: number): number {
  return from + (to - from) * t
}

// 航向角插值（处理 0/360° 跨越）
function lerpHeading(from: number, to: number, t: number): number {
  let delta = to - from
  // 取最短弧度路径
  if (delta > 180) delta -= 360
  if (delta < -180) delta += 360
  let result = from + delta * t
  if (result < 0) result += 360
  if (result >= 360) result -= 360
  return result
}

// 动画帧
function tick(now: number) {
  for (const [id, state] of animationStates) {
    const elapsed = now - state.startTime
    const t = Math.min(elapsed / state.duration, 1)

    state.currentLng = lerp(state.fromLng, state.toLng, t)
    state.currentLat = lerp(state.fromLat, state.toLat, t)
    state.currentHeading = lerpHeading(state.fromHeading, state.toHeading, t)

    state.currentElev = lerp(state.fromElev, state.toElev, t)

    if (t >= 1) {
      // 动画结束：保存最终位置到 lastKnownPositions
      lastKnownPositions.set(id, {
        lng: state.currentLng,
        lat: state.currentLat,
        heading: state.currentHeading,
        elev: state.currentElev,
      })
      animationStates.delete(id)
    }
  }
  rafId = requestAnimationFrame(tick)
}

/**
 * 设置车辆的初始位置（首次加载时调用）
 */
export function setInitialPosition(vehicleId: number, lng: number, lat: number, heading: number, elev: number = 0) {
  lastKnownPositions.set(vehicleId, { lng, lat, heading, elev })
}

/**
 * 启动一个车辆的位移动画
 */
export function startAnimation(
  vehicleId: number,
  fromLng: number, fromLat: number, fromHeading: number,
  toLng: number, toLat: number, toHeading: number,
  toElev: number = 0
) {
  // 优先使用当前动画的插值位置
  // 其次使用上一次动画结束后的已知位置
  // 最后才使用传入的 from 值
  const existing = animationStates.get(vehicleId)
  const lastKnown = lastKnownPositions.get(vehicleId)

  let startLng: number, startLat: number, startHeading: number, startElev: number
  if (existing) {
    startLng = existing.currentLng
    startLat = existing.currentLat
    startHeading = existing.currentHeading
    startElev = existing.currentElev
  } else if (lastKnown) {
    startLng = lastKnown.lng
    startLat = lastKnown.lat
    startHeading = lastKnown.heading
    startElev = lastKnown.elev
  } else {
    startLng = fromLng
    startLat = fromLat
    startHeading = fromHeading
    startElev = 0
  }

  animationStates.set(vehicleId, {
    vehicleId,
    fromLng: startLng, fromLat: startLat, fromHeading: startHeading, fromElev: startElev,
    toLng, toLat, toHeading, toElev,
    startTime: performance.now(),
    duration: ANIMATION_DURATION,
    currentLng: startLng,
    currentLat: startLat,
    currentHeading: startHeading,
    currentElev: startElev,
  })

  // 同时更新 lastKnown 为目标位置（供下次动画回退用）
  lastKnownPositions.set(vehicleId, { lng: toLng, lat: toLat, heading: toHeading, elev: toElev })
}

/**
 * 获取车辆当前插值位置
 * 优先返回动画中间值，否则返回上次已知位置
 */
export function getCurrentPosition(vehicleId: number): { lng: number; lat: number; heading: number; elev: number } | null {
  const state = animationStates.get(vehicleId)
  if (state) return { lng: state.currentLng, lat: state.currentLat, heading: state.currentHeading, elev: state.currentElev }
  return lastKnownPositions.get(vehicleId) || null
}

/**
 * 启动动画循环
 */
export function startAnimator() {
  if (rafId === null) {
    rafId = requestAnimationFrame(tick)
  }
}

/**
 * 停止动画循环并清理
 */
export function stopAnimator() {
  if (rafId !== null) {
    cancelAnimationFrame(rafId)
    rafId = null
  }
  animationStates.clear()
  lastKnownPositions.clear()
}

/**
 * 移除单辆车的动画状态
 */
export function removeAnimation(vehicleId: number) {
  animationStates.delete(vehicleId)
  lastKnownPositions.delete(vehicleId)
}
