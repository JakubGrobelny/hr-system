import { describe, expect, it } from 'vitest'
import { formatDate, formatDateRange, formatTimestamp, formatTimestampDate, todayIsoDate } from './format'

describe('formatDate', () => {
  it('formats ISO dates as dd.mm.yyyy', () => {
    expect(formatDate('2023-02-01')).toBe('01.02.2023')
  })

  it('shows a dash for missing dates', () => {
    expect(formatDate(null)).toBe('—')
    expect(formatDate(undefined)).toBe('—')
  })
})

describe('formatDateRange', () => {
  it('does not repeat what both days share', () => {
    expect(formatDateRange('2026-12-07', '2026-12-11')).toBe('7–11.12.2026')
    expect(formatDateRange('2026-11-30', '2026-12-04')).toBe('30.11–4.12.2026')
    expect(formatDateRange('2026-12-28', '2027-01-03')).toBe('28.12.2026–3.01.2027')
  })

  it('shows a single day once', () => {
    expect(formatDateRange('2026-12-07', '2026-12-07')).toBe('7.12.2026')
  })
})

describe('formatTimestampDate', () => {
  it('uses the calendar day in Warsaw', () => {
    // 23:30 UTC on 14 March is already 15 March in Warsaw.
    expect(formatTimestampDate('2026-03-14T23:30:00+00:00')).toBe('15.03.2026')
  })

  it('shows a dash for missing timestamps', () => {
    expect(formatTimestampDate(null)).toBe('—')
  })
})

describe('formatTimestamp', () => {
  it('shows the date and time in Warsaw', () => {
    expect(formatTimestamp('2026-03-14T23:30:00+00:00')).toBe('15.03.2026, 00:30')
  })

  it('shows a dash for missing timestamps', () => {
    expect(formatTimestamp(undefined)).toBe('—')
  })
})

describe('todayIsoDate', () => {
  it('uses the local calendar date with zero padding', () => {
    expect(todayIsoDate(new Date(2026, 0, 5, 23, 30))).toBe('2026-01-05')
  })
})
