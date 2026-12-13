import { describe, expect, it } from 'vitest'
import { formatDays, limitCheck, periodProblem, usesAnnualLeave } from './absenceTypes'
import type { LeaveBalance } from './api'

const balance: LeaveBalance = {
  year: 2027,
  asOf: '2027-01-01',
  annualDays: 20,
  entitledDays: 20,
  entitledDaysAtYearEnd: 20,
  basis: 'Full',
  months: 12,
  higherEntitlementFrom: '2034-01-01',
  adjustmentDays: 0,
  usedDays: 6,
  pendingDays: 2,
  remainingDays: 12,
  onDemandDays: 3,
  onDemandLimit: 4,
  childCareDays: 1,
  childCareLimit: 2,
}

describe('periodProblem', () => {
  const today = '2026-12-13'

  it('accepts a period within one year', () => {
    expect(periodProblem({ type: 'AnnualLeave', startDate: '2027-02-08', endDate: '2027-02-12', today })).toBeNull()
  })

  it('refuses an end before the start and a period across two years', () => {
    expect(periodProblem({ type: 'SickLeave', startDate: '2027-02-08', endDate: '2027-02-05', today })).toContain(
      'wcześniejszy',
    )
    expect(periodProblem({ type: 'UnpaidLeave', startDate: '2026-12-28', endDate: '2027-01-04', today })).toContain(
      'jednego roku',
    )
  })

  it('refuses leave on demand that started before today', () => {
    expect(periodProblem({ type: 'OnDemandLeave', startDate: '2026-12-12', endDate: '2026-12-14', today })).toContain(
      'na żądanie',
    )
    expect(periodProblem({ type: 'OnDemandLeave', startDate: today, endDate: today, today })).toBeNull()
    // Other types can be requested afterwards, e.g. sick leave.
    expect(periodProblem({ type: 'SickLeave', startDate: '2026-12-07', endDate: '2026-12-08', today })).toBeNull()
  })
})

describe('limitCheck', () => {
  it('shows what will be left of the annual leave', () => {
    expect(limitCheck('AnnualLeave', 5, balance)).toEqual({
      message: 'Urlop pozostały w 2027 r. po tym wniosku: 7 dni.',
      exceeded: false,
    })
    expect(limitCheck('AnnualLeave', 13, balance)).toEqual({
      message: 'Wniosek przekracza o 1 dzień urlop pozostały w 2027 r. (12 dni).',
      exceeded: true,
    })
  })

  it('applies the yearly limits of leave on demand and child care', () => {
    expect(limitCheck('OnDemandLeave', 1, balance)?.exceeded).toBe(false)
    expect(limitCheck('OnDemandLeave', 2, balance)).toEqual({
      message: 'Urlop na żądanie w 2027 r.: wykorzystano 3 z 4 dni.',
      exceeded: true,
    })
    expect(limitCheck('ChildCareLeave', 2, balance)?.exceeded).toBe(true)
    expect(limitCheck('ChildCareLeave', 1, balance)?.exceeded).toBe(false)
  })

  it('has nothing to say about types without a limit', () => {
    expect(limitCheck('SickLeave', 30, balance)).toBeNull()
    expect(limitCheck('UnpaidLeave', 30, balance)).toBeNull()
  })
})

describe('usesAnnualLeave', () => {
  it('is true for annual leave and leave on demand only', () => {
    const types = ['AnnualLeave', 'OnDemandLeave', 'ChildCareLeave', 'SickLeave'] as const
    expect(types.map((type) => usesAnnualLeave(type))).toEqual([true, true, false, false])
  })
})

describe('formatDays', () => {
  it('uses "dzień" only for one day', () => {
    expect([1, 2, 5, -1, 0].map(formatDays)).toEqual(['1 dzień', '2 dni', '5 dni', '-1 dzień', '0 dni'])
  })
})
