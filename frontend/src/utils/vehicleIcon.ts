/**
 * 车辆方向图标生成器（Canvas 动态生成 + 缓存）
 * 缓存 key 基于 color，图标朝上固定，方向由 Cesium billboard.rotation 控制
 */

const iconCache = new Map<string, HTMLCanvasElement>()

// 颜色映射
const colorMap: Record<string, string> = {
  offline: '#9e9e9e',  // 灰色
  empty: '#8bc34a',    // 绿色（空载在线）
  loaded: '#ff9800',   // 橙色（满载在线）
  alert: '#f44336',    // 红色（告警）
}

export function getVehicleIcon(status: string): HTMLCanvasElement {
  const key = status
  const cached = iconCache.get(key)
  if (cached) return cached

  const size = 32
  const canvas = document.createElement('canvas')
  canvas.width = size
  canvas.height = size
  const ctx = canvas.getContext('2d')!
  const fillColor = colorMap[status] || '#8bc34a'

  // 绘制箭头（朝上，0°方向）
  ctx.save()
  ctx.translate(size / 2, size / 2)

  // 外圈光晕
  ctx.beginPath()
  ctx.arc(0, 0, 14, 0, Math.PI * 2)
  ctx.fillStyle = fillColor + '33' // 20% opacity
  ctx.fill()

  // 箭头主体（三角形 + 矩形尾部）
  ctx.beginPath()
  ctx.moveTo(0, -12)       // 箭头顶端
  ctx.lineTo(8, 2)         // 右翼
  ctx.lineTo(3, 0)         // 右缺口
  ctx.lineTo(3, 8)         // 右尾
  ctx.lineTo(-3, 8)        // 左尾
  ctx.lineTo(-3, 0)        // 左缺口
  ctx.lineTo(-8, 2)        // 左翼
  ctx.closePath()

  ctx.fillStyle = fillColor
  ctx.fill()
  ctx.strokeStyle = '#000000'
  ctx.lineWidth = 1
  ctx.stroke()

  ctx.restore()

  iconCache.set(key, canvas)
  return canvas
}

export function clearIconCache() {
  iconCache.clear()
}
