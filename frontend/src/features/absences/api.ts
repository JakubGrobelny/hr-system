import { api, withQuery } from '../../api/client'
import type { EntityRef } from '../employees/api'

/**
 * Annual leave and leave on demand (a part of it, art. 167² of the Labour Code) use the annual
 * leave; child care leave (art. 188) is limited to 2 days a year; the other types have no limit.
 */
export type AbsenceType =
  | 'AnnualLeave'
  | 'OnDemandLeave'
  | 'ChildCareLeave'
  | 'OccasionalLeave'
  | 'UnpaidLeave'
  | 'SickLeave'

export type AbsenceRequestStatus = 'Pending' | 'Approved' | 'Rejected' | 'Cancelled'

/**
 * How the year's entitlement was computed: the whole year, proportionally to the months of
 * employment in it, accrued month by month in the year of the first job, or no employment.
 */
export type LeaveEntitlementBasis = 'Full' | 'Prorated' | 'Accruing' | 'NotEmployed'

export interface AbsenceRequest {
  id: string
  employee: EntityRef
  type: AbsenceType
  /** yyyy-mm-dd; the period lies within one calendar year. */
  startDate: string
  endDate: string
  /** The working days of the period. */
  workingDays: number
  /**
   * The employee's working time on those days, as when it was requested: the leave it takes, as
   * leave is counted in hours.
   */
  workingMinutes: number
  /** The employee's note for the approver. */
  comment: string | null
  status: AbsenceRequestStatus
  createdAt: string
  decidedAt: string | null
  decidedBy: EntityRef | null
  /** Why it was rejected. */
  decisionComment: string | null
  cancelledAt: string | null
  /** Whether the signed-in user (its employee) can withdraw it now. */
  canCancel: boolean
  /** Whether the signed-in user can approve or reject it now. */
  canDecide: boolean
}

/** A request waiting for the signed-in user's decision. */
export interface PendingAbsenceRequest {
  id: string
  employee: EntityRef
  type: AbsenceType
  startDate: string
  endDate: string
  workingDays: number
  workingMinutes: number
  comment: string | null
  createdAt: string
  /** The employee's working day now: 8 hours times their working time fraction. */
  dailyMinutes: number
  /** For types using the annual leave: what is left of it in the request's year, this request deducted. */
  remainingMinutes: number | null
}

/**
 * An employee's annual leave in a year, as of `asOf` (today, kept within the year). Leave is
 * counted in minutes: a day of the entitlement is 8 hours (art. 154² §2 of the Labour Code), and a
 * day off takes the employee's working day (`dailyMinutes`), so part-time employees get as many
 * days off as full-time ones.
 */
export interface LeaveBalance {
  year: number
  asOf: string
  /** The employee's working time fraction, e.g. 3/4. */
  workingTimeNumerator: number
  workingTimeDenominator: number
  /** The employee's working day: 8 hours times the fraction. */
  dailyMinutes: number
  /** 20 or 26 days of full-time work, depending on seniority. */
  annualDays: number
  /** Days of 8 hours the employee is entitled to by `asOf`: prorated or accrued, and proportional to the working time. */
  entitledDays: number
  entitledMinutes: number
  /** The same at the end of the year; more than `entitledMinutes` while leave accrues. */
  entitledMinutesAtYearEnd: number
  basis: LeaveEntitlementBasis
  /** The months `entitledDays` was computed from. */
  months: number
  /** The day seniority reaches 10 years, from which the annual leave is 26 days. */
  higherEntitlementFrom: string
  /** HR's corrections, e.g. leave carried over from the previous year. */
  adjustmentMinutes: number
  /** Approved annual leave and leave on demand. */
  usedMinutes: number
  /** Such requests waiting for a decision; they are deducted already. */
  pendingMinutes: number
  remainingMinutes: number
  /** Leave on demand and child care leave are limited in days. */
  onDemandDays: number
  onDemandLimit: number
  childCareDays: number
  childCareLimit: number
}

export interface LeaveAdjustment {
  id: string
  year: number
  /** Minutes added (positive) or taken away (negative). */
  minutes: number
  reason: string
  createdBy: EntityRef
  createdAt: string
}

/** An employee's leave in a year, as HR sees it. */
export interface EmployeeLeave {
  employee: EntityRef
  balance: LeaveBalance
  /** Oldest first. */
  adjustments: LeaveAdjustment[]
  requests: AbsenceRequest[]
}

/** An absence in the absence calendar: approved, or pending for those who may see requests. */
export interface AbsenceCalendarEntry {
  id: string
  /** The whole period (yyyy-mm-dd), also where it reaches beyond the requested range. */
  startDate: string
  endDate: string
  /** Null when the signed-in user may not see it: only that the employee is away. */
  type: AbsenceType | null
  status: Extract<AbsenceRequestStatus, 'Approved' | 'Pending'>
}

export interface AbsenceCalendarRow {
  employee: EntityRef
  team: EntityRef | null
  /**
   * The signed-in user sees the pending requests and the types: it is them, they decide on the
   * employee's requests, or they are HR. Anyone else sees only approved absences, without types.
   */
  canSeeDetails: boolean
  /** The signed-in user decides on the employee's requests, so they can open them. */
  canReview: boolean
  /** By start date. */
  absences: AbsenceCalendarEntry[]
}

/** Who is away when: everyone employed on a day from `from` to `to`, by last name. */
export interface AbsenceCalendar {
  from: string
  to: string
  employees: AbsenceCalendarRow[]
}

export interface CreateAbsenceRequest {
  type: AbsenceType
  startDate: string
  endDate: string
  comment: string | null
}

export interface CreateLeaveAdjustmentRequest {
  /** Added (positive) or taken away (negative); a day of leave is 480. */
  minutes: number
  reason: string
}

export const absenceKeys = {
  all: ['absences'] as const,
  mine: (year: number) => ['absences', 'mine', year] as const,
  balance: (year: number) => ['absences', 'balance', year] as const,
  pending: ['absences', 'pending'] as const,
  detail: (id: string) => ['absences', 'detail', id] as const,
  employeeLeave: (employeeId: string, year: number) => ['absences', 'employee', employeeId, year] as const,
  calendar: (from: string, to: string, teamId: string | null) => ['absences', 'calendar', from, to, teamId] as const,
}

export const absencesApi = {
  /** The signed-in employee's requests starting in the year. */
  getMine: (year: number) => api.get<AbsenceRequest[]>(withQuery('/api/absences', { year: String(year) })),
  getBalance: (year: number) => api.get<LeaveBalance>(withQuery('/api/absences/balance', { year: String(year) })),
  create: (request: CreateAbsenceRequest) => api.post<AbsenceRequest>('/api/absences', request),
  cancel: (id: string) => api.post<AbsenceRequest>(`/api/absences/${id}/cancel`),
  getPending: () => api.get<PendingAbsenceRequest[]>('/api/absences/pending'),
  getById: (id: string) => api.get<AbsenceRequest>(`/api/absences/${id}`),
  approve: (id: string) => api.post<AbsenceRequest>(`/api/absences/${id}/approve`),
  reject: (id: string, comment: string) => api.post<AbsenceRequest>(`/api/absences/${id}/reject`, { comment }),
  /** The absences of a team's employees, or of everyone's without `teamId`; at most 366 days. */
  getCalendar: (from: string, to: string, teamId: string | null) =>
    api.get<AbsenceCalendar>(withQuery('/api/absences/calendar', { from, to, teamId })),

  /** For HR. */
  getEmployeeLeave: (employeeId: string, year: number) =>
    api.get<EmployeeLeave>(`/api/hr/employees/${employeeId}/leave/${year}`),
  /** For HR. */
  addAdjustment: (employeeId: string, year: number, request: CreateLeaveAdjustmentRequest) =>
    api.post<EmployeeLeave>(`/api/hr/employees/${employeeId}/leave/${year}/adjustments`, request),
}
