import { describe, expect, it } from 'vitest'
import type { AbsenceCalendarEntry, AbsenceCalendarRow } from '../absences/api'
import {
  absenceLink,
  absenceOn,
  absentWorkingDays,
  addMonths,
  formatMonth,
  groupByTeam,
  isMonth,
  listAbsences,
  monthDays,
  weekdayShort,
} from './calendarMonth'

const leave: AbsenceCalendarEntry = {
  id: 'a1',
  startDate: '2026-11-27',
  endDate: '2026-12-02',
  type: 'AnnualLeave',
  status: 'Approved',
}
const sick: AbsenceCalendarEntry = { id: 'a2', startDate: '2026-12-07', endDate: '2026-12-07', type: null, status: 'Pending' }

const row = (id: string, team: string | null, overrides: Partial<AbsenceCalendarRow> = {}): AbsenceCalendarRow => ({
  employee: { id, name: id },
  team: team === null ? null : { id: team, name: team },
  canSeeDetails: false,
  canReview: false,
  absences: [],
  ...overrides,
})

describe('months', () => {
  it('accepts only supported months', () => {
    expect(isMonth('2026-12')).toBe(true)
    expect(isMonth('2026-13')).toBe(false)
    expect(isMonth('2026-1')).toBe(false)
    expect(isMonth('1989-12')).toBe(false)
    expect(isMonth(null)).toBe(false)
  })

  it('moves across years', () => {
    expect(addMonths('2026-12', 1)).toBe('2027-01')
    expect(addMonths('2026-01', -1)).toBe('2025-12')
    expect(addMonths('2026-05', 0)).toBe('2026-05')
  })

  it('lists the days and names the month', () => {
    expect(monthDays('2028-02')).toHaveLength(29)
    expect(monthDays('2026-12').at(-1)).toBe('2026-12-31')
    expect(formatMonth('2026-12')).toBe('Grudzień 2026')
    expect(weekdayShort('2026-12-14')).toBe('Pn')
    expect(weekdayShort('2026-12-20')).toBe('Nd')
  })
})

describe('absences', () => {
  it('finds the absence of a day, also one starting in the previous month', () => {
    expect(absenceOn([leave, sick], '2026-12-01')).toBe(leave)
    expect(absenceOn([leave, sick], '2026-12-07')).toBe(sick)
    expect(absenceOn([leave, sick], '2026-12-03')).toBeUndefined()
  })

  it('counts the working days away', () => {
    const weekdays = (day: string) => !['Sa', 'Su'].includes(new Date(`${day}T00:00:00Z`).toUTCString().slice(0, 2))
    // 1–2 December (Tuesday, Wednesday) and 7 December (Monday).
    expect(absentWorkingDays([leave, sick], monthDays('2026-12'), weekdays)).toBe(3)
  })
})

describe('groupByTeam', () => {
  it('sorts teams by name and puts employees without a team last', () => {
    const groups = groupByTeam([row('a', null), row('b', 'Zespół B'), row('c', 'Analitycy'), row('d', 'Zespół B')])
    expect(groups.map((group) => group.team?.name ?? null)).toEqual(['Analitycy', 'Zespół B', null])
    expect(groups[1].rows.map((r) => r.employee.id)).toEqual(['b', 'd'])
  })
})

describe('listAbsences', () => {
  it('lists everyone’s absences by start date', () => {
    const later = row('a', null, { absences: [sick] })
    const earlier = row('b', null, { absences: [leave] })
    expect(listAbsences([later, earlier, row('c', null)]).map((item) => [item.row.employee.id, item.absence.id])).toEqual([
      ['b', 'a1'],
      ['a', 'a2'],
    ])
  })
})

describe('absenceLink', () => {
  it('opens own absences and those the user decides on', () => {
    expect(absenceLink(row('me', null), leave, 'me')).toBe('/absences?year=2026')
    expect(absenceLink(row('x', null, { canReview: true }), sick, 'me')).toBe('/approvals/absences/a2')
    expect(absenceLink(row('x', null, { canSeeDetails: true }), sick, 'me')).toBeNull()
  })
})
