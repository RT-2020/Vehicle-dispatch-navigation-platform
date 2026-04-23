<template>
  <div class="track-panel" v-if="visible">
    <div class="panel-header">
      <div class="header-title">
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" width="16" height="16">
          <path d="M13 2L3 14h9l-1 8 10-12h-9l1-8z"/>
        </svg>
        <span>历史轨迹回放</span>
      </div>
      <button class="header-close" @click="visible = false">&times;</button>
    </div>

    <div class="section">
      <div class="form-group">
        <label class="form-label">选择车辆</label>
        <select v-model="selectedVehicleId" class="form-select">
          <option :value="null">-- 请选择车辆 --</option>
          <option v-for="v in store.vehicleList" :key="v.id" :value="v.id">{{ v.plateNumber }}</option>
        </select>
      </div>

      <div class="form-row">
        <div class="form-group flex-1">
          <label class="form-label">开始时间</label>
          <input type="datetime-local" v-model="timeFrom" class="form-input" />
        </div>
        <div class="form-group flex-1">
          <label class="form-label">结束时间</label>
          <input type="datetime-local" v-model="timeTo" class="form-input" />
        </div>
      </div>

      <div class="form-actions">
        <button @click="queryTrack" :disabled="!selectedVehicleId || loading" class="btn btn-primary">
          {{ loading ? '查询中...' : '查询轨迹' }}
        </button>
        <button v-if="trackData.length" @click="clearTrackData" class="btn btn-outline">清除</button>
      </div>

      <div v-if="trackData.length" class="track-info">
        <span class="track-stat">{{ trackData.length }} 个轨迹点</span>
        <span class="track-stat">{{ formatDuration(trackData) }}</span>
      </div>
    </div>

    <div v-if="trackData.length" class="section playback-section">
      <div class="playback-bar">
        <button @click="togglePlayback" class="btn-play">
          <svg v-if="!playing" viewBox="0 0 24 24" fill="currentColor" width="16" height="16"><path d="M8 5v14l11-7z"/></svg>
          <svg v-else viewBox="0 0 24 24" fill="currentColor" width="16" height="16"><path d="M6 19h4V5H6v14zm8-14v14h4V5h-4z"/></svg>
        </button>

        <div class="progress-wrap">
          <input type="range" :min="0" :max="trackData.length - 1" v-model.number="currentFrame"
            class="progress-slider" @input="seekFrame" />
        </div>

        <select v-model="speed" class="speed-select" @change="resetPlaybackInterval">
          <option :value="1">1x</option>
          <option :value="2">2x</option>
          <option :value="4">4x</option>
          <option :value="8">8x</option>
        </select>
      </div>

      <div class="playback-time">
        <span>{{ currentTimeLabel }}</span>
        <span>/</span>
        <span>{{ totalTimeLabel }}</span>
      </div>
    </div>
  </div>

  <button v-else class="fab-btn" @click="visible = true" title="历史轨迹回放">
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" width="20" height="20">
      <path d="M13 2L3 14h9l-1 8 10-12h-9l1-8z"/>
    </svg>
  </button>
</template>

<script setup lang="ts">
import { ref, computed, onUnmounted } from 'vue'
import type { VehiclePositionHistory } from '../types'
import { vehiclesApi } from '../api'
import { useVehicleStore } from '../stores/useVehicleStore'

const props = defineProps<{ cesiumMap: any }>()
const store = useVehicleStore()

const visible = ref(true)
const selectedVehicleId = ref<number | null>(null)
const timeFrom = ref('')
const timeTo = ref('')
const trackData = ref<VehiclePositionHistory[]>([])
const loading = ref(false)

const playing = ref(false)
const currentFrame = ref(0)
const speed = ref(1)
let playTimer: ReturnType<typeof setInterval> | null = null

const currentTimeLabel = computed(() => {
  if (!trackData.value.length) return '--:--:--'
  const p = trackData.value[currentFrame.value]
  return p ? new Date(p.recordedAt).toLocaleTimeString('zh-CN') : '--:--:--'
})

const totalTimeLabel = computed(() => {
  if (trackData.value.length < 2) return '--:--:--'
  return new Date(trackData.value[trackData.value.length - 1].recordedAt).toLocaleTimeString('zh-CN')
})

function formatDuration(data: VehiclePositionHistory[]) {
  if (data.length < 2) return '0秒'
  const ms = new Date(data[data.length - 1].recordedAt).getTime() - new Date(data[0].recordedAt).getTime()
  const sec = Math.round(ms / 1000)
  if (sec < 60) return sec + '秒'
  if (sec < 3600) return Math.floor(sec / 60) + '分' + (sec % 60) + '秒'
  return Math.floor(sec / 3600) + '时' + Math.floor((sec % 3600) / 60) + '分'
}

async function queryTrack() {
  if (!selectedVehicleId.value) return
  loading.value = true
  stopPlayback()
  try {
    const params: Record<string, string> = {}
    if (timeFrom.value) params.from = new Date(timeFrom.value).toISOString()
    if (timeTo.value) params.to = new Date(timeTo.value).toISOString()
    trackData.value = await vehiclesApi.getHistory(selectedVehicleId.value, params.from, params.to)
    currentFrame.value = 0
    if (trackData.value.length > 0) {
      props.cesiumMap?.showTrack(trackData.value)
    } else {
      alert('该时间范围内无轨迹数据')
    }
  } catch (e: any) {
    alert('查询轨迹失败: ' + (e.response?.data?.message || e.message))
  } finally {
    loading.value = false
  }
}

function clearTrackData() {
  stopPlayback()
  trackData.value = []
  currentFrame.value = 0
  props.cesiumMap?.clearTrack()
}

function togglePlayback() {
  if (playing.value) {
    stopPlayback()
  } else {
    startPlayback()
  }
}

function startPlayback() {
  if (trackData.value.length < 2) return
  playing.value = true
  if (currentFrame.value >= trackData.value.length - 1) currentFrame.value = 0
  resetPlaybackInterval()
}

function stopPlayback() {
  playing.value = false
  if (playTimer) {
    clearInterval(playTimer)
    playTimer = null
  }
}

function resetPlaybackInterval() {
  if (playTimer) clearInterval(playTimer)
  if (!playing.value) return
  const interval = Math.max(50, 300 / speed.value)
  playTimer = setInterval(() => {
    if (currentFrame.value >= trackData.value.length - 1) {
      stopPlayback()
      return
    }
    currentFrame.value++
    applyFrame()
  }, interval)
}

function seekFrame() {
  applyFrame()
}

function applyFrame() {
  const p = trackData.value[currentFrame.value]
  if (p) {
    props.cesiumMap?.updateTrackPoint(p.lat, p.lng, p.elevation ?? undefined)
  }
}

onUnmounted(() => stopPlayback())
</script>

<style scoped>
.track-panel {
  position: absolute;
  right: 12px;
  bottom: 12px;
  z-index: 10;
  width: 300px;
  background: rgba(12, 16, 26, 0.94);
  backdrop-filter: blur(12px);
  border: 1px solid rgba(79, 195, 247, 0.15);
  border-radius: 12px;
  color: #e0e0e0;
  font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', sans-serif;
}
.panel-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 12px 16px;
  border-bottom: 1px solid rgba(79, 195, 247, 0.12);
  background: linear-gradient(135deg, rgba(255, 235, 59, 0.06), transparent);
}
.header-title {
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 14px;
  font-weight: 700;
  color: #fff9c4;
}
.header-title svg { color: #ffeb3b; }
.header-close {
  background: none;
  border: none;
  color: #546e7a;
  font-size: 20px;
  cursor: pointer;
  line-height: 1;
}
.header-close:hover { color: #fff; }

.section {
  padding: 12px 16px;
  border-bottom: 1px solid rgba(255, 255, 255, 0.05);
}
.section:last-child { border-bottom: none; }

.form-group { margin-bottom: 8px; }
.form-label {
  display: block;
  font-size: 11px;
  color: #78909c;
  margin-bottom: 4px;
  font-weight: 500;
}
.form-select, .form-input {
  width: 100%;
  padding: 7px 10px;
  border-radius: 6px;
  border: 1px solid rgba(255, 255, 255, 0.1);
  background: rgba(255, 255, 255, 0.04);
  color: #e0e0e0;
  font-size: 12px;
  outline: none;
  box-sizing: border-box;
}
.form-select:focus, .form-input:focus { border-color: rgba(255, 235, 59, 0.5); }
.form-select option { background: #1a2030; }
.form-input::-webkit-calendar-picker-indicator { filter: invert(0.7); }
.form-row { display: flex; gap: 8px; }
.flex-1 { flex: 1; }

.form-actions {
  display: flex;
  gap: 8px;
  margin-top: 10px;
}
.btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 5px;
  padding: 7px 14px;
  border: none;
  border-radius: 6px;
  cursor: pointer;
  font-size: 12px;
  font-weight: 600;
  transition: all 0.2s;
  flex: 1;
}
.btn:disabled { opacity: 0.35; cursor: not-allowed; }
.btn-primary { background: linear-gradient(135deg, #f9a825, #f57f17); color: #000; }
.btn-primary:not(:disabled):hover { background: linear-gradient(135deg, #fbc02d, #f9a825); }
.btn-outline {
  background: transparent;
  border: 1px solid rgba(255, 235, 59, 0.3);
  color: #ffeb3b;
}
.btn-outline:not(:disabled):hover { background: rgba(255, 235, 59, 0.08); }

.track-info {
  display: flex;
  gap: 12px;
  margin-top: 8px;
  justify-content: center;
}
.track-stat {
  font-size: 11px;
  color: #ffeb3b;
  background: rgba(255, 235, 59, 0.08);
  padding: 3px 10px;
  border-radius: 10px;
}

.playback-section { padding: 10px 16px 14px; }
.playback-bar {
  display: flex;
  align-items: center;
  gap: 8px;
}
.btn-play {
  width: 32px;
  height: 32px;
  border-radius: 50%;
  border: none;
  background: linear-gradient(135deg, #f9a825, #f57f17);
  color: #000;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
  transition: transform 0.15s;
}
.btn-play:hover { transform: scale(1.1); }

.progress-wrap { flex: 1; }
.progress-slider {
  width: 100%;
  height: 4px;
  -webkit-appearance: none;
  appearance: none;
  background: rgba(255, 235, 59, 0.2);
  border-radius: 2px;
  outline: none;
}
.progress-slider::-webkit-slider-thumb {
  -webkit-appearance: none;
  width: 14px;
  height: 14px;
  border-radius: 50%;
  background: #ffeb3b;
  cursor: pointer;
  border: 2px solid #000;
}

.speed-select {
  width: 50px;
  padding: 4px;
  border-radius: 4px;
  border: 1px solid rgba(255, 235, 59, 0.3);
  background: rgba(0, 0, 0, 0.3);
  color: #ffeb3b;
  font-size: 11px;
  font-weight: 600;
  text-align: center;
  outline: none;
}
.speed-select option { background: #1a2030; }

.playback-time {
  display: flex;
  gap: 4px;
  justify-content: center;
  margin-top: 6px;
  font-size: 11px;
  color: #78909c;
}

.fab-btn {
  position: absolute;
  right: 12px;
  bottom: 12px;
  z-index: 10;
  width: 44px;
  height: 44px;
  border-radius: 50%;
  border: 1px solid rgba(255, 235, 59, 0.3);
  background: rgba(12, 16, 26, 0.9);
  color: #ffeb3b;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.2s;
  backdrop-filter: blur(8px);
}
.fab-btn:hover {
  background: rgba(255, 235, 59, 0.15);
  border-color: #ffeb3b;
  transform: scale(1.1);
}
</style>
