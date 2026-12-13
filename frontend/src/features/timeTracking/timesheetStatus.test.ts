import { describe, expect, it } from 'vitest'
import { submitAvailability } from './timesheetStatus'

const currentMonday = '2026-12-07'
const lastMonday = '2026-11-30'
const open = { currentMonday, weekClosed: false, runningTimerDate: null }

describe('submitAvailability', () => {
  it('offers to submit a past week that has not been submitted', () => {
    expect(submitAvailability({ ...open, monday: lastMonday, status: null })).toEqual({
      kind: 'available',
      resubmit: false,
    })
  })

  it('offers to submit a rejected week again', () => {
    expect(submitAvailability({ ...open, monday: lastMonday, status: 'Rejected' })).toEqual({
      kind: 'available',
      resubmit: true,
    })
  })

  it('hides the button while the week waits for a decision or after it was approved', () => {
    for (const status of ['Submitted', 'Approved'] as const) {
      expect(submitAvailability({ ...open, monday: lastMonday, status })).toEqual({ kind: 'hidden' })
      expect(submitAvailability({ ...open, monday: lastMonday, status, weekClosed: true })).toEqual({ kind: 'hidden' })
    }
  })

  it('blocks a week lying in closed settlement periods', () => {
    for (const status of [null, 'Rejected'] as const) {
      expect(submitAvailability({ ...open, monday: lastMonday, status, weekClosed: true }).kind).toBe('blocked')
    }
  })

  it('blocks future weeks', () => {
    expect(submitAvailability({ ...open, monday: '2026-12-14', status: null }).kind).toBe('blocked')
  })

  it('blocks the week while a timer started in it or earlier runs', () => {
    const check = (runningTimerDate: string) =>
      submitAvailability({ ...open, monday: lastMonday, status: null, runningTimerDate }).kind

    expect(check('2026-12-06')).toBe('blocked')
    expect(check('2026-11-20')).toBe('blocked')
    expect(check('2026-12-07')).toBe('available')
  })
})
