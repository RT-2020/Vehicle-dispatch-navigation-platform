import * as signalR from '@microsoft/signalr'
import { ref, onUnmounted } from 'vue'

export function useSignalR() {
  const connection = new signalR.HubConnectionBuilder()
    .withUrl('/hubs/monitor')
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .build()

  const connected = ref(false)

  const start = async () => {
    try {
      await connection.start()
      connected.value = true
      console.log('SignalR 已连接')
    } catch (err) {
      console.error('SignalR 连接失败:', err)
    }
  }

  const on = (event: string, callback: (...args: any[]) => void) => {
    connection.on(event, callback)
  }

  const off = (event: string, callback: (...args: any[]) => void) => {
    connection.off(event, callback)
  }

  connection.onreconnected(() => { connected.value = true })
  connection.onclose(() => { connected.value = false })

  onUnmounted(() => {
    connection.stop()
  })

  return { connection, connected, start, on, off }
}
