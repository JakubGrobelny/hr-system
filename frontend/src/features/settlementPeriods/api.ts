import { api } from '../../api/client'
import type { EntityRef } from '../employees/api'

export interface Holiday {
  /** yyyy-mm-dd */
  date: string
  name: string
}

/** A calendar month as a settlement period: its working time norm and whether it is closed. */
export interface SettlementPeriod {
  year: number
  /** 1–12 */
  month: number
  startDate: string
  endDate: string
  /** Days from Monday to Friday that are not public holidays. */
  workingDays: number
  /** The working time norm of a full-time employee (art. 130 of the Labour Code). */
  normHours: number
  holidays: Holiday[]
  closedAt: string | null
  closedBy: EntityRef | null
  /** Timesheets of weeks overlapping the month that wait for a decision; they block closing. */
  pendingTimesheets: number
  /** Timers started in the month or earlier that still run; they block closing. */
  runningTimers: number
  /** Absence requests overlapping the month that wait for a decision; they block closing. */
  pendingAbsenceRequests: number
  /** The month has ended, is open and nothing blocks closing it. */
  canClose: boolean
}

export const settlementPeriodKeys = {
  all: ['settlementPeriods'] as const,
  year: (year: number) => ['settlementPeriods', year] as const,
}

export const settlementPeriodsApi = {
  getYear: (year: number) => api.get<SettlementPeriod[]>(`/api/admin/settlement-periods/${year}`),
  close: ({ year, month }: Pick<SettlementPeriod, 'year' | 'month'>) =>
    api.post<SettlementPeriod>(`/api/admin/settlement-periods/${year}/${month}/close`),
}
