import { describe, expect, it } from 'vitest'
import type { MonthlyWorkTime } from './api'
import { monthOfWeek, monthProgress } from './monthWorkTime'

describe('monthOfWeek', () => {
  it('takes the month of the Thursday', () => {
    // 30 November – 6 December 2026: Thursday is 3 December.
    expect(monthOfWeek('2026-11-30')).toEqual({ year: 2026, month: 12 })
    // 28 December 2026 – 3 January 2027: Thursday is 31 December.
    expect(monthOfWeek('2026-12-28')).toEqual({ year: 2026, month: 12 })
    // 29 December 2025 – 4 January 2026: Thursday is 1 January.
    expect(monthOfWeek('2025-12-29')).toEqual({ year: 2026, month: 1 })
  })
})

describe('monthProgress', () => {
  const month: MonthlyWorkTime = {
    year: 2026,
    month: 12,
    workingDays: 21,
    workingTimeNumerator: 3,
    workingTimeDenominator: 4,
    normMinutes: 120 * 60,
    absenceMinutes: 2 * 360,
    workedSeconds: 50 * 3600 + 59,
  }

  it('deducts absences from the norm and compares the time worked', () => {
    expect(monthProgress(month)).toEqual({ toWorkMinutes: 108 * 60, workedMinutes: 50 * 60, differenceMinutes: -58 * 60 })
  })

  it('never asks for less than nothing', () => {
    expect(monthProgress({ ...month, absenceMinutes: 130 * 60, workedSeconds: 0 }).toWorkMinutes).toBe(0)
  })
})
