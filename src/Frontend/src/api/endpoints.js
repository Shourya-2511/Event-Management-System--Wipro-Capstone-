import client from './client';

const data = (promise) => promise.then((res) => res.data);

/** Drops empty values so they are not sent as query parameters. */
const clean = (params = {}) =>
  Object.fromEntries(Object.entries(params).filter(([, v]) => v !== '' && v !== null && v !== undefined));

export const authApi = {
  login: (body) => data(client.post('/auth/login', body)),
  register: (body) => data(client.post('/auth/register', body)),
  forgotPassword: (email) => data(client.post('/auth/forgot-password', { email })),
  resetPassword: (body) => data(client.post('/auth/reset-password', body)),
  me: () => data(client.get('/auth/me')),
  updateProfile: (body) => data(client.put('/auth/me', body)),
  changePassword: (body) => data(client.post('/auth/change-password', body)),
};

export const eventsApi = {
  browse: (params) => data(client.get('/events', { params: clean(params) })),
  managed: (params) => data(client.get('/events/managed', { params: clean(params) })),
  get: (id) => data(client.get(`/events/${id}`)),
  create: (body) => data(client.post('/events', body)),
  update: (id, body) => data(client.put(`/events/${id}`, body)),
  publish: (id) => data(client.post(`/events/${id}/publish`)),
  cancel: (id) => data(client.post(`/events/${id}/cancel`)),
  complete: (id) => data(client.post(`/events/${id}/complete`)),
  remove: (id) => data(client.delete(`/events/${id}`)),
  attendance: (id) => data(client.get(`/events/${id}/attendance`)),
  markAttendance: (id, bookingId, attended) =>
    data(client.put(`/events/${id}/bookings/${bookingId}/attendance`, { attended })),
};

export const bookingsApi = {
  book: (eventId) => data(client.post('/bookings', { eventId })),
  mine: () => data(client.get('/bookings/mine')),
  cancel: (bookingId) => data(client.post(`/bookings/${bookingId}/cancel`)),
};

export const reportsApi = {
  dashboard: () => data(client.get('/reports/dashboard')),
};

export const adminApi = {
  users: (params) => data(client.get('/admin/users', { params: clean(params) })),
  changeRole: (id, role) => data(client.put(`/admin/users/${id}/role`, { role })),
  setStatus: (id, isActive) => data(client.put(`/admin/users/${id}/status`, { isActive })),
  systemReport: () => data(client.get('/admin/reports/system')),
};

export const notificationsApi = {
  mine: (take = 50) => data(client.get('/notifications/mine', { params: { take } })),
  markRead: (id) => data(client.post(`/notifications/${id}/read`)),
};
