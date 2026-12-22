import type { Dashboard, Material, Movement, Order, OrderStatus, Product, Requirement, User } from './types'

const TOKEN_KEY = 'factoryflow.token'

export class ApiError extends Error {
  constructor(
    public status: number,
    message: string,
  ) {
    super(message)
  }
}

export const tokenStore = {
  get(): string | null {
    try {
      return typeof window === 'undefined' ? null : localStorage.getItem(TOKEN_KEY)
    } catch {
      return null
    }
  },
  set(token: string | null) {
    try {
      if (token) localStorage.setItem(TOKEN_KEY, token)
      else localStorage.removeItem(TOKEN_KEY)
    } catch {
      /* storage blocked: session-only */
    }
  },
}

/** ASP.NET Core returns RFC 7807 ProblemDetails; validation errors carry an `errors` map. */
export function problemMessage(body: unknown, status: number): string {
  const p = body as { title?: string; errors?: Record<string, string[]> } | null
  if (p?.errors) {
    const first = Object.values(p.errors)[0]?.[0]
    if (first) return first
  }
  return p?.title ?? `Lỗi ${status}`
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers)
  if (init.body) headers.set('Content-Type', 'application/json')
  const token = tokenStore.get()
  if (token) headers.set('Authorization', `Bearer ${token}`)
  const res = await fetch(path, { ...init, headers })
  const body = res.status === 204 ? null : await res.json().catch(() => null)
  if (!res.ok) {
    if (res.status === 401) tokenStore.set(null)
    throw new ApiError(res.status, problemMessage(body, res.status))
  }
  return body as T
}

const post = <T>(path: string, data?: unknown) =>
  request<T>(path, { method: 'POST', body: data === undefined ? undefined : JSON.stringify(data) })

export const api = {
  login: (email: string, password: string) => post<{ accessToken: string }>('/api/auth/login', { email, password }),
  me: () => request<User>('/api/auth/me'),
  dashboard: () => request<Dashboard>('/api/dashboard'),
  materials: (search = '', lowStock = false) =>
    request<Material[]>(`/api/materials?search=${encodeURIComponent(search)}&lowStock=${lowStock}`),
  receive: (id: number, quantity: number, note: string) => post<Material>(`/api/materials/${id}/receipts`, { quantity, note }),
  movements: (id: number) => request<Movement[]>(`/api/materials/${id}/movements`),
  products: () => request<Product[]>('/api/products'),
  orders: (status?: OrderStatus) => request<Order[]>(`/api/production-orders${status ? `?status=${status}` : ''}`),
  createOrder: (productId: number, quantity: number, dueDate: string) =>
    post<Order>('/api/production-orders', { productId, quantity, dueDate }),
  requirements: (code: string) => request<Requirement[]>(`/api/production-orders/${code}/requirements`),
  release: (code: string) => post<Order>(`/api/production-orders/${code}/release`),
  start: (code: string) => post<Order>(`/api/production-orders/${code}/start`),
  complete: (code: string, producedQuantity: number, scrapQuantity: number) =>
    post<Order>(`/api/production-orders/${code}/complete`, { producedQuantity, scrapQuantity }),
  cancel: (code: string) => post<Order>(`/api/production-orders/${code}/cancel`),
}
