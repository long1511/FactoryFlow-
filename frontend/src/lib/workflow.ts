import type { OrderStatus, Role } from './types'

export type OrderAction = 'release' | 'start' | 'complete' | 'cancel'

export const STATUS_LABEL: Record<OrderStatus, string> = {
  Draft: 'Nháp',
  Released: 'Đã cấp vật tư',
  InProgress: 'Đang sản xuất',
  Completed: 'Hoàn thành',
  Cancelled: 'Đã huỷ',
}

export const ACTION_LABEL: Record<OrderAction, string> = {
  release: 'Cấp vật tư',
  start: 'Bắt đầu',
  complete: 'Báo hoàn thành',
  cancel: 'Huỷ',
}

/** Mirrors the backend rules so the UI only offers buttons that will succeed. The API still enforces them. */
const RULES: Record<OrderAction, { from: OrderStatus[]; roles: Role[] }> = {
  release: { from: ['Draft'], roles: ['Admin', 'Planner'] },
  start: { from: ['Released'], roles: ['Admin', 'Operator'] },
  complete: { from: ['InProgress'], roles: ['Admin', 'Operator'] },
  cancel: { from: ['Draft', 'Released'], roles: ['Admin', 'Planner'] },
}

export function availableActions(status: OrderStatus, role: Role): OrderAction[] {
  return (Object.keys(RULES) as OrderAction[]).filter((a) => RULES[a].from.includes(status) && RULES[a].roles.includes(role))
}

export const canPlan = (role: Role) => role === 'Admin' || role === 'Planner'

export function isOverdue(dueDate: string, status: OrderStatus, today = new Date()): boolean {
  if (status === 'Completed' || status === 'Cancelled') return false
  return dueDate < today.toISOString().slice(0, 10)
}
