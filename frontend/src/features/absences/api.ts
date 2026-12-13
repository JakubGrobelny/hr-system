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
  /** The working days of the period: the days of leave it takes. */
  workingDays: number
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
  comment: string | null
  createdAt: string
  /** For types using the annual leave: what is left of it in the request's year, this request deducted. */
  remainingDays: number | null
}

/** An employee's annual leave in a year, as of `asOf` (today, kept within the year). */
export interface LeaveBalance {
  year: number
  asOf: string
  /** 20 or 26 days, depending on seniority. */
  annualDays: number
  /** What the employee is entitled to by `asOf`: prorated or accrued. */
  entitledDays: number
  /** The same at the end of the year; more than `entitledDays` while leave accrues. */
  entitledDaysAtYearEnd: number
  basis: LeaveEntitlementBasis
  /** The months `entitledDays` was computed from. */
  months: number
  /** The day seniority reaches 10 years, from which the annual leave is 26 days. */
  higherEntitlementFrom: string
  /** HR's corrections, e.g. leave carried over from the previous year. */
  adjustmentDays: number
  /** Approved annual leave and leave on demand. */
  usedDays: number
  /** Such requests waiting for a decision; they are deducted already. */
  pendingDays: number
  remainingDays: number
  onDemandDays: number
  onDemandLimit: number
  childCareDays: number
  childCareLimit: number
}

export interface LeaveAdjustment {
  id: string
  year: number
  /** Added (positive) or taken away (negative). */
  days: number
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

export interface CreateAbsenceRequest {
  type: AbsenceType
  startDate: string
  endDate: string
  comment: string | null
}

export interface CreateLeaveAdjustmentRequest {
  days: number
  reason: string
}

export const absenceKeys = {
  all: ['absences'] as const,
  mine: (year: number) => ['absences', 'mine', year] as const,
  balance: (year: number) => ['absences', 'balance', year] as const,
  pending: ['absences', 'pending'] as const,
  detail: (id: string) => ['absences', 'detail', id] as const,
  employeeLeave: (employeeId: string, year: number) => ['absences', 'employee', employeeId, year] as const,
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

  /** For HR. */
  getEmployeeLeave: (employeeId: string, year: number) =>
    api.get<EmployeeLeave>(`/api/hr/employees/${employeeId}/leave/${year}`),
  /** For HR. */
  addAdjustment: (employeeId: string, year: number, request: CreateLeaveAdjustmentRequest) =>
    api.post<EmployeeLeave>(`/api/hr/employees/${employeeId}/leave/${year}/adjustments`, request),
}
