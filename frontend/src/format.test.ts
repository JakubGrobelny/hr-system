import { describe, expect, it } from 'vitest'
import { formatDate, todayIsoDate } from './format'

describe('formatDate', () => {
  it('formats ISO dates as dd.mm.yyyy', () => {
    expect(formatDate('2023-02-01')).toBe('01.02.2023')
  })

  it('shows a dash for missing dates', () => {
    expect(formatDate(null)).toBe('—')
    expect(formatDate(undefined)).toBe('—')
  })
})

describe('todayIsoDate', () => {
  it('uses the local calendar date with zero padding', () => {
    expect(todayIsoDate(new Date(2026, 0, 5, 23, 30))).toBe('2026-01-05')
  })
})
