import { describe, expect, it } from 'vitest'
import { deputyPeriodProblem } from './deputies'

describe('deputyPeriodProblem', () => {
  const today = '2026-12-15'

  it('accepts a period starting today or later', () => {
    expect(deputyPeriodProblem({ startDate: today, endDate: today, today })).toBeNull()
    expect(deputyPeriodProblem({ startDate: '2026-12-21', endDate: '2027-01-08', today })).toBeNull()
  })

  it('refuses a period starting in the past', () => {
    expect(deputyPeriodProblem({ startDate: '2026-12-14', endDate: '2026-12-20', today })).toContain('przeszłości')
  })

  it('refuses a period ending before it starts', () => {
    expect(deputyPeriodProblem({ startDate: '2026-12-20', endDate: '2026-12-19', today })).toContain('Koniec')
  })
})
