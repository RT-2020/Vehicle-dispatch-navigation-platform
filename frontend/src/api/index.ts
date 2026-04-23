import axios from 'axios'

const api = axios.create({
  baseURL: '/api',
  timeout: 10000
})

// 车辆 API
export const vehiclesApi = {
  getAll: () => api.get('/vehicles').then(r => r.data),
  getById: (id: number) => api.get(`/vehicles/${id}`).then(r => r.data),
  updateLoadStatus: (id: number, loadStatus: string) =>
    api.put(`/vehicles/${id}/load-status`, { loadStatus }).then(r => r.data),
  getHistory: (id: number, from?: string, to?: string) =>
    api.get(`/vehicles/${id}/history`, { params: { from, to } }).then(r => r.data),
}

// 路网 API
export const roadsApi = {
  getAll: () => api.get('/roads').then(r => r.data),
  getNodes: () => api.get('/roads/nodes').then(r => r.data),
  create: (data: any) => api.post('/roads', data).then(r => r.data),
  update: (id: number, data: any) => api.put(`/roads/${id}`, data).then(r => r.data),
  delete: (id: number) => api.delete(`/roads/${id}`).then(r => r.data),
  rebuildTopology: () => api.post('/roads/rebuild-topology').then(r => r.data),
}

// 路线 API
export const routesApi = {
  calculate: (vehicleId: number, destinationNodeId: number, loadStatus: string) =>
    api.post('/routes/calculate', { vehicleId, destinationNodeId, loadStatus }).then(r => r.data),
}

// 调度 API
export const dispatchApi = {
  getAll: (status?: string) => api.get('/dispatch', { params: { status } }).then(r => r.data),
  create: (vehicleId: number, destinationNodeId: number) =>
    api.post('/dispatch', { vehicleId, destinationNodeId }).then(r => r.data),
  updateStatus: (id: number, status: string) =>
    api.put(`/dispatch/${id}/status`, { status }).then(r => r.data),
}

// 告警 API
export const alertsApi = {
  getAll: (isResolved?: boolean) =>
    api.get('/alerts', { params: { isResolved } }).then(r => r.data),
}

export default api
