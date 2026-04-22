<template>
  <div class="alert-bar" v-if="alerts.length > 0">
    <div v-for="a in alerts.slice(0, 5)" :key="a.id" class="alert-item" @click="flyTo(a)">
      <span class="alert-icon">!</span>
      <span>{{ a.vehiclePlate || '车' + a.vehicleId }} 偏航 {{ a.deviationDistance.toFixed(1) }}m</span>
      <span class="alert-time">{{ formatTime(a.createdAt) }}</span>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { DeviationAlert } from '../types'

defineProps<{ alerts: DeviationAlert[] }>()

const emit = defineEmits<{
  (e: 'flyTo', alert: DeviationAlert): void
}>()

function formatTime(t: string) {
  return new Date(t).toLocaleTimeString('zh-CN', { hour: '2-digit', minute: '2-digit', second: '2-digit' })
}

function flyTo(a: DeviationAlert) {
  emit('flyTo', a)
}
</script>

<style scoped>
.alert-bar {
  position: absolute; bottom: 10px; left: 50%; transform: translateX(-50%); z-index: 10;
  background: rgba(180, 30, 30, 0.9); color: #fff; border-radius: 8px;
  padding: 8px 14px; max-width: 600px; min-width: 300px;
}
.alert-item {
  display: flex; align-items: center; gap: 8px; padding: 4px 0;
  cursor: pointer; font-size: 13px;
}
.alert-item:hover { text-decoration: underline; }
.alert-icon {
  display: inline-flex; align-items: center; justify-content: center;
  width: 20px; height: 20px; border-radius: 50%; background: #ffeb3b;
  color: #b71c1c; font-weight: bold; font-size: 13px;
}
.alert-time { color: #ffcdd2; font-size: 11px; margin-left: auto; }
</style>
