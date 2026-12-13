import { describe, expect, it } from 'vitest'
import {
  addDays,
  businessToday,
  dayName,
  formatDuration,
  formatElapsed,
  formatTime,
  formatWeekRange,
  isIsoDate,
  startOfWeek,
  suggestEntryTimes,
  weekDays,
} from './week'

describe('suggestEntryTimes', () => {
  it('proposes the hour after the last entry', () => {
    expect(suggestEntryTimes(['12:30:00', '10:00:00'])).toEqual({ startTime: '12:30', endTime: '13:30' })
  })

  it('stops at midnight', () => {
    expect(suggestEntryTimes(['23:30:00'])).toEqual({ startTime: '23:30', endTime: '00:00' })
  })

  it('falls back to 9:00–10:00 for an empty or full day', () => {
    expect(suggestEntryTimes([])).toEqual({ startTime: '09:00', endTime: '10:00' })
    expect(suggestEntryTimes(['00:00:00'])).toEqual({ startTime: '09:00', endTime: '10:00' })
  })
})

describe('businessToday', () => {
  it('uses the calendar day in Warsaw', () => {
    // 23:30 UTC on 14 March is already 15 March in Warsaw.
    expect(businessToday(new Date('2026-03-14T23:30:00Z'))).toBe('2026-03-15')
  })
})

describe('startOfWeek', () => {
  it('returns the Monday of the week', () => {
    expect(startOfWeek('2026-12-07')).toBe('2026-12-07')
    expect(startOfWeek('2026-12-10')).toBe('2026-12-07')
    expect(startOfWeek('2026-12-13')).toBe('2026-12-07')
  })

  it('crosses month and year boundaries', () => {
    expect(startOfWeek('2027-01-01')).toBe('2026-12-28')
  })

  it('is not shifted by daylight saving time', () => {
    expect(startOfWeek('2027-03-28')).toBe('2027-03-22')
  })
})

describe('weekDays', () => {
  it('lists Monday to Sunday', () => {
    expect(weekDays('2026-12-28')).toEqual([
      '2026-12-28',
      '2026-12-29',
      '2026-12-30',
      '2026-12-31',
      '2027-01-01',
      '2027-01-02',
      '2027-01-03',
    ])
  })
})

describe('addDays', () => {
  it('moves by whole weeks', () => {
    expect(addDays('2026-12-07', -7)).toBe('2026-11-30')
  })
})

describe('isIsoDate', () => {
  it('accepts only yyyy-mm-dd dates', () => {
    expect(isIsoDate('2026-12-07')).toBe(true)
    expect(isIsoDate('07.12.2026')).toBe(false)
    expect(isIsoDate('2026-13-45')).toBe(false)
    expect(isIsoDate(null)).toBe(false)
  })
})

describe('dayName', () => {
  it('names the day of the week', () => {
    expect(dayName('2026-12-07')).toBe('Poniedziałek')
    expect(dayName('2026-12-13')).toBe('Niedziela')
  })
})

describe('formatWeekRange', () => {
  it('shortens the range within a month', () => {
    expect(formatWeekRange('2026-12-07')).toBe('7–13.12.2026')
  })

  it('shows both months or years when they differ', () => {
    expect(formatWeekRange('2026-11-30')).toBe('30.11–6.12.2026')
    expect(formatWeekRange('2026-12-28')).toBe('28.12.2026–3.01.2027')
  })
})

describe('formatTime', () => {
  it('drops the seconds', () => {
    expect(formatTime('09:05:00')).toBe('09:05')
  })

  it('shows an entry ending at midnight as 24:00', () => {
    expect(formatTime('00:00:00', true)).toBe('24:00')
    expect(formatTime('00:00:00')).toBe('00:00')
  })
})

describe('formatDuration', () => {
  it('shows hours and minutes', () => {
    expect(formatDuration(12_600)).toBe('3:30')
    expect(formatDuration(0)).toBe('0:00')
    expect(formatDuration(40 * 3600 + 59)).toBe('40:00')
  })
})

describe('formatElapsed', () => {
  it('shows hours, minutes and seconds', () => {
    expect(formatElapsed(5025)).toBe('1:23:45')
    expect(formatElapsed(-3)).toBe('0:00:00')
  })
})
