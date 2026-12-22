import { describe, expect, it } from 'vitest'
import { problemMessage } from './api'
import { availableActions, isOverdue } from './workflow'

describe('availableActions', () => {
  it('follows status and role', () => {
    expect(availableActions('Draft', 'Planner')).toEqual(['release', 'cancel'])
    expect(availableActions('Draft', 'Operator')).toEqual([])
    expect(availableActions('Released', 'Operator')).toEqual(['start'])
    expect(availableActions('InProgress', 'Planner')).toEqual([])
    expect(availableActions('InProgress', 'Admin')).toEqual(['complete'])
    expect(availableActions('Completed', 'Admin')).toEqual([])
  })
})

describe('isOverdue', () => {
  const today = new Date('2026-12-22T08:00:00Z')
  it('only counts open orders past their due date', () => {
    expect(isOverdue('2026-12-21', 'Released', today)).toBe(true)
    expect(isOverdue('2026-12-22', 'Released', today)).toBe(false)
    expect(isOverdue('2026-12-01', 'Completed', today)).toBe(false)
  })
})

describe('problemMessage', () => {
  it('reads ProblemDetails and validation errors', () => {
    expect(problemMessage({ title: 'Thiếu vật tư' }, 422)).toBe('Thiếu vật tư')
    expect(problemMessage({ title: 'One or more validation errors occurred.', errors: { Quantity: ['Quantity must be between 1 and 100000.'] } }, 400)).toBe(
      'Quantity must be between 1 and 100000.',
    )
    expect(problemMessage(null, 500)).toBe('Lỗi 500')
  })
})
