import { describe, expect, it } from 'vitest'
import {
  formatDays,
  formatDaysOff,
  formatHours,
  formatLeave,
  formatWorkingTime,
  limitCheck,
  periodProblem,
  usesAnnualLeave,
} from './absenceTypes'
import type { LeaveBalance } from './api'

const day = 480

const balance: LeaveBalance = {
  year: 2027,
  asOf: '2027-01-01',
  workingTimeNumerator: 1,
  workingTimeDenominator: 1,
  dailyMinutes: day,
  annualDays: 20,
  entitledDays: 20,
  entitledMinutes: 20 * day,
  entitledMinutesAtYearEnd: 20 * day,
  basis: 'Full',
  months: 12,
  higherEntitlementFrom: '2034-01-01',
  adjustmentMinutes: 0,
  usedMinutes: 6 * day,
  pendingMinutes: 2 * day,
  remainingMinutes: 12 * day,
  onDemandDays: 3,
  onDemandLimit: 4,
  childCareDays: 1,
  childCareLimit: 2,
}

/** Half time: 10 days of 8 hours, used 4 hours a day off. */
const halfTime: LeaveBalance = {
  ...balance,
  workingTimeNumerator: 1,
  workingTimeDenominator: 2,
  dailyMinutes: 240,
  entitledDays: 10,
  entitledMinutes: 10 * day,
  entitledMinutesAtYearEnd: 10 * day,
  usedMinutes: 0,
  pendingMinutes: 0,
  remainingMinutes: 10 * day,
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
      message: 'Urlop pozostały w 2027 r. po tym wniosku: 56 h (7 dni).',
      exceeded: false,
    })
    expect(limitCheck('AnnualLeave', 13, balance)).toEqual({
      message: 'Wniosek przekracza o 8 h (1 dzień) urlop pozostały w 2027 r.: 96 h (12 dni).',
      exceeded: true,
    })
  })

  it('takes the employee’s working day for each day off', () => {
    // 80 hours at 4 hours a day: 20 days off.
    expect(limitCheck('AnnualLeave', 20, halfTime)?.exceeded).toBe(false)
    expect(limitCheck('AnnualLeave', 21, halfTime)).toEqual({
      message: 'Wniosek przekracza o 4 h (1 dzień) urlop pozostały w 2027 r.: 80 h (20 dni).',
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

describe('formatHours', () => {
  it('shows minutes only when the hours are not whole', () => {
    expect([4800, 1600, -90, 0, 30].map(formatHours)).toEqual(['80 h', '26 h 40 min', '-1 h 30 min', '0 h', '0 h 30 min'])
  })
})

describe('formatDaysOff and formatLeave', () => {
  it('count the employee’s working days, with a fraction for an incomplete one', () => {
    expect(formatDaysOff(4800, 240)).toBe('20 dni')
    expect(formatDaysOff(3120, 480)).toBe('6,5 dnia')
    expect(formatLeave(4800, 240)).toBe('80 h (20 dni)')
    expect(formatLeave(-480, 480)).toBe('-8 h (-1 dzień)')
  })
})

describe('formatWorkingTime', () => {
  it('names full time and fractions of it', () => {
    expect(formatWorkingTime(1, 1)).toBe('pełny etat')
    expect(formatWorkingTime(3, 4)).toBe('3/4 etatu')
  })
})
