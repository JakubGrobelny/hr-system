/**
 * Helpers of the absence calendar. Months are "yyyy-mm" and days "yyyy-mm-dd", as in the API; the
 * arithmetic is done on the strings, so no time zone can shift a day.
 */

import type { AbsenceCalendarEntry, AbsenceCalendarRow } from '../absences/api'
import { absencesPath } from '../absences/paths'
import { absenceApprovalPath } from '../approvals/paths'
import { firstYear, lastYear } from '../calendar/api'
import type { EntityRef } from '../employees/api'
import { monthName } from '../settlementPeriods/periodStatus'
import { addDays } from '../timeTracking/week'

/** A month the calendar can show: "yyyy-mm" within the years the server supports. */
export function isMonth(value: string | null): value is string {
  if (value === null || !/^\d{4}-(0[1-9]|1[0-2])$/.test(value)) return false
  const year = Number(value.slice(0, 4))
  return year >= firstYear && year <= lastYear
}

export const monthOf = (isoDate: string) => isoDate.slice(0, 7)

export function addMonths(month: string, count: number): string {
  const index = Number(month.slice(0, 4)) * 12 + Number(month.slice(5, 7)) - 1 + count
  return `${Math.floor(index / 12)}-${String((index % 12) + 1).padStart(2, '0')}`
}

/** "Grudzień 2026". */
export const formatMonth = (month: string) => `${monthName(Number(month.slice(5, 7)))} ${month.slice(0, 4)}`

/** Every day of the month. */
export function monthDays(month: string): string[] {
  const days: string[] = []
  for (let day = `${month}-01`; day.startsWith(month); day = addDays(day, 1)) days.push(day)
  return days
}

const weekdayLetters = ['Pn', 'Wt', 'Śr', 'Cz', 'Pt', 'So', 'Nd']

/** "Pn" … "Nd". */
export function weekdayShort(isoDate: string): string {
  const day = new Date(`${isoDate}T00:00:00Z`).getUTCDay()
  return weekdayLetters[(day + 6) % 7]
}

/** The absence covering the day, if any (an employee's absences do not overlap). */
export const absenceOn = (absences: readonly AbsenceCalendarEntry[], day: string) =>
  absences.find((absence) => absence.startDate <= day && day <= absence.endDate)

/** How many of the days are working days on which the employee is away, approved or not. */
export const absentWorkingDays = (
  absences: readonly AbsenceCalendarEntry[],
  days: readonly string[],
  isWorkingDay: (day: string) => boolean,
) => days.filter((day) => isWorkingDay(day) && absenceOn(absences, day) !== undefined).length

export interface TeamGroup {
  /** Null for employees without a team. */
  team: EntityRef | null
  rows: AbsenceCalendarRow[]
}

/** Rows by team: teams alphabetically, employees without a team last; the rows keep their order. */
export function groupByTeam(rows: readonly AbsenceCalendarRow[]): TeamGroup[] {
  const groups = new Map<string | null, TeamGroup>()
  for (const row of rows) {
    const key = row.team?.id ?? null
    const group = groups.get(key) ?? { team: row.team, rows: [] }
    group.rows.push(row)
    groups.set(key, group)
  }
  return [...groups.values()].sort((a, b) => {
    if (a.team === null || b.team === null) return a.team === null ? (b.team === null ? 0 : 1) : -1
    return a.team.name.localeCompare(b.team.name, 'pl')
  })
}

export interface ListedAbsence {
  row: AbsenceCalendarRow
  absence: AbsenceCalendarEntry
}

/** The rows' absences in one list, by start date, then by the employees' order. */
export const listAbsences = (rows: readonly AbsenceCalendarRow[]): ListedAbsence[] =>
  rows
    .flatMap((row) => row.absences.map((absence) => ({ row, absence })))
    .sort((a, b) => a.absence.startDate.localeCompare(b.absence.startDate))

/**
 * Where the signed-in user opens the absence: their own on their absences page, one they decide on
 * on its approval page. Others' absences do not open.
 */
export function absenceLink(row: AbsenceCalendarRow, absence: AbsenceCalendarEntry, myEmployeeId: string | undefined) {
  if (row.employee.id === myEmployeeId) return absencesPath(Number(absence.startDate.slice(0, 4)))
  if (row.canReview) return absenceApprovalPath(absence.id)
  return null
}
