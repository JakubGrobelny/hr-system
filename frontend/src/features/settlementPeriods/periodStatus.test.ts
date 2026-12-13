import { describe, expect, it } from 'vitest'
import { closeBlockers, monthName, periodState } from './periodStatus'

const november = { startDate: '2026-11-01', endDate: '2026-11-30', closedAt: null }

describe('periodState', () => {
  it('can close a month only after its last day', () => {
    expect(periodState(november, '2026-10-31')).toBe('notStarted')
    expect(periodState(november, '2026-11-01')).toBe('inProgress')
    expect(periodState(november, '2026-11-30')).toBe('inProgress')
    expect(periodState(november, '2026-12-01')).toBe('open')
  })

  it('shows a closed month as closed', () => {
    expect(periodState({ ...november, closedAt: '2026-12-02T09:00:00+01:00' }, '2026-12-13')).toBe('closed')
  })
})

describe('closeBlockers', () => {
  it('lists pending timesheets, running timers and pending absence requests', () => {
    expect(closeBlockers({ pendingTimesheets: 0, runningTimers: 0, pendingAbsenceRequests: 0 })).toEqual([])
    expect(closeBlockers({ pendingTimesheets: 2, runningTimers: 1, pendingAbsenceRequests: 3 })).toEqual([
      'Timesheety czekające na decyzję: 2',
      'Uruchomione timery: 1',
      'Wnioski o nieobecność czekające na decyzję: 3',
    ])
  })
})

describe('monthName', () => {
  it('names the months in Polish', () => {
    expect([1, 5, 12].map(monthName)).toEqual(['Styczeń', 'Maj', 'Grudzień'])
  })
})
