import type {
  AuthSession,
  AuthUser,
  BenchmarkSuite,
  Dashboard,
  ModelEndpoint,
  PagedResponse,
  PlaygroundResponse,
  ReportExport,
  RunComparison,
  RunDetail,
  RunSummary,
  SystemStatus,
  UserSettings,
} from './types'

const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL as string | undefined) ?? 'http://localhost:8080'

type RequestInitWithRetry = RequestInit & { skipRefresh?: boolean }

async function request<T>(path: string, init: RequestInitWithRetry = {}): Promise<T> {
  const response = await fetch(`${API_BASE_URL}${path}`, {
    ...init,
    credentials: 'include',
    headers: {
      'Content-Type': 'application/json',
      ...(init.headers ?? {}),
    },
  })

  if (response.status === 401 && !init.skipRefresh && !path.startsWith('/api/auth/')) {
    const refreshResponse = await fetch(`${API_BASE_URL}/api/auth/refresh`, {
      method: 'POST',
      credentials: 'include',
      headers: {
        'Content-Type': 'application/json',
      },
    })

    if (refreshResponse.ok) {
      return request<T>(path, { ...init, skipRefresh: true })
    }
  }

  if (!response.ok) {
    const payload = await response.json().catch(() => null)
    const message =
      payload?.detail ??
      payload?.title ??
      payload?.message ??
      `Request failed with status ${response.status}`
    throw new Error(message)
  }

  if (response.status === 204) {
    return undefined as T
  }

  const contentType = response.headers.get('content-type') ?? ''
  if (contentType.includes('application/json')) {
    return (await response.json()) as T
  }

  return (await response.text()) as T
}

export const api = {
  baseUrl: API_BASE_URL,
  getCurrentUser: () => request<AuthUser>('/api/auth/me'),
  login: (payload: { email: string; password: string }) =>
    request<AuthSession>('/api/auth/login', { method: 'POST', body: JSON.stringify(payload) }),
  register: (payload: { email: string; password: string; displayName: string }) =>
    request<AuthSession>('/api/auth/register', { method: 'POST', body: JSON.stringify(payload) }),
  logout: () => request<{ message: string }>('/api/auth/logout', { method: 'POST' }),
  getSettings: () => request<UserSettings>('/api/settings'),
  updateSettings: (payload: UserSettings) =>
    request<UserSettings>('/api/settings', { method: 'PUT', body: JSON.stringify(payload) }),
  getDashboard: () => request<Dashboard>('/api/dashboard'),
  listModels: (search = '') =>
    request<PagedResponse<ModelEndpoint>>(`/api/models?includeDisabled=true&search=${encodeURIComponent(search)}`),
  getModel: (id: string) => request<ModelEndpoint>(`/api/models/${id}`),
  createModel: (payload: unknown) =>
    request<ModelEndpoint>('/api/models', { method: 'POST', body: JSON.stringify(payload) }),
  updateModel: (id: string, payload: unknown) =>
    request<ModelEndpoint>(`/api/models/${id}`, { method: 'PUT', body: JSON.stringify(payload) }),
  deleteModel: (id: string) => request<void>(`/api/models/${id}`, { method: 'DELETE' }),
  testModel: (id: string) => request('/api/models/' + id + '/test', { method: 'POST' }),
  duplicateModel: (id: string) =>
    request<ModelEndpoint>(`/api/models/${id}/duplicate`, { method: 'POST' }),
  getAvailableModels: (id: string) => request<string[]>(`/api/models/${id}/available-models`),
  listSuites: (search = '') =>
    request<PagedResponse<BenchmarkSuite>>(`/api/benchmark-suites?search=${encodeURIComponent(search)}`),
  getSuite: (id: string) => request<BenchmarkSuite>(`/api/benchmark-suites/${id}`),
  createSuite: (payload: unknown) =>
    request<BenchmarkSuite>('/api/benchmark-suites', { method: 'POST', body: JSON.stringify(payload) }),
  updateSuite: (id: string, payload: unknown) =>
    request<BenchmarkSuite>(`/api/benchmark-suites/${id}`, { method: 'PUT', body: JSON.stringify(payload) }),
  duplicateSuite: (id: string) =>
    request<BenchmarkSuite>(`/api/benchmark-suites/${id}/duplicate`, { method: 'POST' }),
  deleteSuite: (id: string) => request<void>(`/api/benchmark-suites/${id}`, { method: 'DELETE' }),
  addCase: (suiteId: string, payload: unknown) =>
    request(`/api/benchmark-suites/${suiteId}/cases`, { method: 'POST', body: JSON.stringify(payload) }),
  updateCase: (caseId: string, payload: unknown) =>
    request(`/api/benchmark-cases/${caseId}`, { method: 'PUT', body: JSON.stringify(payload) }),
  deleteCase: (caseId: string) => request<void>(`/api/benchmark-cases/${caseId}`, { method: 'DELETE' }),
  reorderCases: (suiteId: string, orderedCaseIds: string[]) =>
    request(`/api/benchmark-suites/${suiteId}/cases/order`, {
      method: 'PUT',
      body: JSON.stringify({ orderedCaseIds }),
    }),
  importSuite: (jsonPayload: string) =>
    request<BenchmarkSuite>('/api/benchmark-suites/import', {
      method: 'POST',
      body: JSON.stringify({ jsonPayload }),
    }),
  listRuns: () => request<PagedResponse<RunSummary>>('/api/runs'),
  getRun: (id: string) => request<RunDetail>(`/api/runs/${id}`),
  createRun: (payload: unknown) =>
    request<RunSummary>('/api/runs', { method: 'POST', body: JSON.stringify(payload) }),
  cancelRun: (id: string) => request(`/api/runs/${id}/cancel`, { method: 'POST' }),
  retryRun: (id: string) => request<RunSummary>(`/api/runs/${id}/retry`, { method: 'POST' }),
  deleteRun: (id: string) => request<void>(`/api/runs/${id}`, { method: 'DELETE' }),
  getComparison: (id: string, params: URLSearchParams) =>
    request<RunComparison>(`/api/runs/${id}/comparison?${params.toString()}`),
  getReport: (id: string) => request<ReportExport>(`/api/reports/${id}`),
  getReportJsonUrl: (id: string) => `${API_BASE_URL}/api/reports/${id}/json`,
  getReportCsvUrl: (id: string) => `${API_BASE_URL}/api/reports/${id}/csv`,
  getReportMarkdownUrl: (id: string) => `${API_BASE_URL}/api/reports/${id}/markdown`,
  getReportPrintUrl: (id: string) => `${API_BASE_URL}/api/reports/${id}/print`,
  playgroundCompletion: (payload: unknown) =>
    request<PlaygroundResponse>('/api/playground/completions', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  playgroundCompare: (payload: unknown) =>
    request<PlaygroundResponse[]>('/api/playground/compare', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  getSystemStatus: () => request<SystemStatus>('/api/system/status'),
}
