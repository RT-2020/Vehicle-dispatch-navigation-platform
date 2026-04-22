import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'
import path from 'path'

export default defineConfig({
  plugins: [vue()],
  resolve: {
    alias: { '@': path.resolve(__dirname, 'src') },
  },
  server: {
    port: 5173,
    proxy: {
      '/api': { target: 'http://localhost:6100', changeOrigin: true },
      '/hubs': {
        target: 'http://localhost:6100',
        changeOrigin: true,
        ws: true,
      },
    },
  },
  define: {
    CESIUM_BASE_URL: JSON.stringify(
      'https://cesium.com/downloads/cesiumjs/releases/1.119/Build/Cesium/',
    ),
  },
})
