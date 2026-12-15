import type { MonthlyWorkTime } from './api'
import { addDays } from './week'

/** The month a week belongs to: the one its Thursday is in, as for ISO weeks. */
export function monthOfWeek(monday: string): { year: number; month: number } {
  const thursday = addDays(monday, 3)
  return { year: Number(thursday.slice(0, 4)), month: Number(thursday.slice(5, 7)) }
}

export interface MonthProgress {
  /** The norm less the approved absences, never below zero. */
  toWorkMinutes: number
  /** Whole minutes of finished entries. */
  workedMinutes: number
  /** Worked less to work: negative while time is missing. */
  differenceMinutes: number
}

export function monthProgress({ normMinutes, absenceMinutes, workedSeconds }: MonthlyWorkTime): MonthProgress {
  const toWorkMinutes = Math.max(0, normMinutes - absenceMinutes)
  const workedMinutes = Math.floor(workedSeconds / 60)
  return { toWorkMinutes, workedMinutes, differenceMinutes: workedMinutes - toWorkMinutes }
}
