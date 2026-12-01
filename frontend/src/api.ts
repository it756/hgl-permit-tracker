import type { ApiResponse, LoginResult } from './types'

const apiBase = (import.meta.env.VITE_API_BASE_URL || 'http://localhost:5170/api/v1').replace(/\/$/, '')
let accessToken: string | null = null
let refreshRequest: Promise<LoginResult | null> | null = null
const inFlightGetRequests = new Map<string, Promise<unknown>>()

export function setAccessToken(token: string | null) {
  accessToken = token
}

export class ApiError extends Error {
  status: number
  details: string[]

  constructor(message: string, status: number, details: string[] = []) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.details = details
  }
}

async function parseResponse<T>(response: Response): Promise<T> {
  if (response.status === 204) return undefined as T
  const payload = await response.json().catch(() => null) as ApiResponse<T> | null
  if (!response.ok || payload?.isSuccess === false) {
    const details = payload?.errors ?? []
    throw new ApiError(payload?.message || `Request failed (${response.status})`, response.status, details)
  }
  if (payload && 'data' in payload) return payload.data as T
  return payload as T
}

function refreshAccessToken(): Promise<LoginResult | null> {
  if (!refreshRequest) {
    refreshRequest = performTokenRefresh().finally(() => { refreshRequest = null })
  }
  return refreshRequest
}

async function performTokenRefresh(): Promise<LoginResult | null> {
  try {
    const response = await fetch(`${apiBase}/Auth/refresh`, { method: 'POST', credentials: 'include' })
    if (!response.ok) return null
    const result = await parseResponse<LoginResult>(response)
    setAccessToken(result.accessToken)
    return result
  } catch {
    return null
  }
}

export function apiRequest<T>(path: string, init: RequestInit = {}, canRefresh = true): Promise<T> {
  const method = (init.method ?? 'GET').toUpperCase()
  if (method !== 'GET') return performApiRequest<T>(path, init, canRefresh)

  const key = `${path}|${accessToken ?? ''}|${canRefresh}`
  const existing = inFlightGetRequests.get(key)
  if (existing) return existing as Promise<T>

  const request = performApiRequest<T>(path, init, canRefresh)
  inFlightGetRequests.set(key, request)
  void request.then(
    () => { if (inFlightGetRequests.get(key) === request) inFlightGetRequests.delete(key) },
    () => { if (inFlightGetRequests.get(key) === request) inFlightGetRequests.delete(key) },
  )
  return request
}

async function performApiRequest<T>(path: string, init: RequestInit, canRefresh: boolean): Promise<T> {
  const headers = new Headers(init.headers)
  if (init.body && !headers.has('Content-Type')) headers.set('Content-Type', 'application/json')
  if (accessToken) headers.set('Authorization', `Bearer ${accessToken}`)
  const response = await fetch(`${apiBase}${path}`, { ...init, headers, credentials: 'include' })

  if (response.status === 401 && canRefresh && !path.toLowerCase().includes('/auth/')) {
    if (await refreshAccessToken()) return apiRequest<T>(path, init, false)
    setAccessToken(null)
    window.dispatchEvent(new Event('session-expired'))
  }

  return parseResponse<T>(response)
}

export async function signIn(email: string, password: string): Promise<LoginResult> {
  const result = await apiRequest<LoginResult>('/Auth/login', {
    method: 'POST',
    body: JSON.stringify({ email, password, rememberMe: true }),
  }, false)
  setAccessToken(result.accessToken)
  return result
}

export async function resumeSession(): Promise<LoginResult | null> {
  return refreshAccessToken()
}

export async function signOut(): Promise<void> {
  try {
    await apiRequest<boolean>('/Auth/logout', { method: 'POST' })
  } finally {
    setAccessToken(null)
  }
}

export async function downloadFile(path: string, filename: string): Promise<void> {
  const headers = new Headers()
  if (accessToken) headers.set('Authorization', `Bearer ${accessToken}`)
  const response = await fetch(`${apiBase}${path}`, { headers, credentials: 'include' })
  if (response.status === 401 && await refreshAccessToken()) return downloadFile(path, filename)
  if (!response.ok) throw new ApiError('Could not download the file.', response.status)
  const url = URL.createObjectURL(await response.blob())
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = filename
  anchor.click()
  URL.revokeObjectURL(url)
}
