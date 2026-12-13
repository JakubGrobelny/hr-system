import { describe, expect, it } from 'vitest'
import { submitAvailability } from './timesheetStatus'

const currentMonday = '2026-12-07'
const lastMonday = '2026-11-30'

describe('submitAvailability', () => {
  it('offers to submit a past week that has not been submitted', () => {
    expect(submitAvailability({ monday: lastMonday, currentMonday, status: null, runningTimerDate: null })).toEqual({
      kind: 'available',
      resubmit: false,
    })
  })

  it('offers to submit a rejected week again', () => {
    expect(
      submitAvailability({ monday: lastMonday, currentMonday, status: 'Rejected', runningTimerDate: null }),
    ).toEqual({ kind: 'available', resubmit: true })
  })

  it('hides the button while the week waits for a decision or after it was approved', () => {
    for (const status of ['Submitted', 'Approved'] as const) {
      expect(submitAvailability({ monday: lastMonday, currentMonday, status, runningTimerDate: null })).toEqual({
        kind: 'hidden',
      })
    }
  })

  it('blocks future weeks', () => {
    expect(
      submitAvailability({ monday: '2026-12-14', currentMonday, status: null, runningTimerDate: null }).kind,
    ).toBe('blocked')
  })

  it('blocks the week while a timer started in it or earlier runs', () => {
    const check = (runningTimerDate: string) =>
      submitAvailability({ monday: lastMonday, currentMonday, status: null, runningTimerDate }).kind

    expect(check('2026-12-06')).toBe('blocked')
    expect(check('2026-11-20')).toBe('blocked')
    expect(check('2026-12-07')).toBe('available')
  })
})
