import { api, withQuery } from '../../api/client'
import type { EntityRef } from '../employees/api'

/**
 * A time entry. `date`, `startTime` and `endTime` are in the company's time zone (Europe/Warsaw);
 * an `endTime` of 00:00 means midnight at the end of the day.
 */
export interface TimeEntry {
  id: string
  project: EntityRef
  client: EntityRef
  description: string
  /** yyyy-mm-dd */
  date: string
  /** HH:mm:ss */
  startTime: string
  /** HH:mm:ss; null while the timer is running. */
  endTime: string | null
  startedAt: string
  endedAt: string | null
  /** Null while the timer is running. */
  durationSeconds: number | null
  /**
   * False for entries of an archived project, of a closed settlement period, and of a week whose
   * timesheet is submitted or approved.
   */
  isEditable: boolean
  isRunning: boolean
}

export type TimesheetStatus = 'Submitted' | 'Approved' | 'Rejected'

export interface TimesheetHistoryEntry {
  status: TimesheetStatus
  changedAt: string
  changedBy: EntityRef
  comment: string | null
}

/** An employee's week and its approval state; `id` and `status` are null until it is submitted. */
export interface Timesheet {
  id: string | null
  employee: EntityRef
  /** Monday, yyyy-mm-dd. */
  weekStart: string
  status: TimesheetStatus | null
  submittedAt: string | null
  decidedAt: string | null
  decidedBy: EntityRef | null
  /** Why it was rejected. */
  decisionComment: string | null
  /** Finished entries of the week. */
  totalSeconds: number
  /** Oldest first. */
  history: TimesheetHistoryEntry[]
}

/** A timesheet waiting for the signed-in user's decision. */
export interface TimesheetSummary {
  id: string
  employee: EntityRef
  weekStart: string
  status: TimesheetStatus
  submittedAt: string
  totalSeconds: number
}

export interface TimesheetDetail {
  timesheet: Timesheet
  entries: TimeEntry[]
  /** Whether the signed-in user can approve or reject it now. */
  canDecide: boolean
}

/** An active project the signed-in employee is assigned to, i.e. can register time in. */
export interface TimeTrackingProject {
  id: string
  name: string
  client: EntityRef
}

export interface SaveTimeEntryRequest {
  projectId: string
  description: string
  date: string
  /** HH:mm:ss */
  startTime: string
  /** HH:mm:ss; 00:00:00 means midnight at the end of the day. */
  endTime: string
}

export interface TimerRequest {
  projectId: string
  description: string
}

/** The signed-in employee's working time in a calendar month (a settlement period). */
export interface MonthlyWorkTime {
  year: number
  month: number
  /** Days from Monday to Friday that are not public holidays. */
  workingDays: number
  /** The employee's working time fraction, e.g. 3/4. */
  workingTimeNumerator: number
  workingTimeDenominator: number
  /** The employee's norm: the full-time norm (art. 130 of the Labour Code) times the fraction. */
  normMinutes: number
  /** The working time of approved absences in the month, which lowers the time to work (art. 130 §3). */
  absenceMinutes: number
  /** Finished entries of the month; a running timer does not count yet. */
  workedSeconds: number
}

/**
 * Timesheets are under the same root as entries: a change of an entry changes its week's total,
 * and a timesheet decision changes whether its entries are editable.
 */
export const timeTrackingKeys = {
  all: ['timeTracking'] as const,
  projects: ['timeTracking', 'projects'] as const,
  entries: (from: string, to: string) => ['timeTracking', 'entries', from, to] as const,
  timer: ['timeTracking', 'timer'] as const,
  timesheetWeek: (monday: string) => ['timeTracking', 'timesheets', 'week', monday] as const,
  pendingTimesheets: ['timeTracking', 'timesheets', 'pending'] as const,
  timesheet: (id: string) => ['timeTracking', 'timesheets', 'detail', id] as const,
  month: (year: number, month: number) => ['timeTracking', 'months', year, month] as const,
}

export const timeTrackingApi = {
  getProjects: () => api.get<TimeTrackingProject[]>('/api/time-tracking/projects'),
  getEntries: (from: string, to: string) =>
    api.get<TimeEntry[]>(withQuery('/api/time-tracking/entries', { from, to })),
  createEntry: (request: SaveTimeEntryRequest) => api.post<TimeEntry>('/api/time-tracking/entries', request),
  updateEntry: (id: string, request: SaveTimeEntryRequest) =>
    api.put<TimeEntry>(`/api/time-tracking/entries/${id}`, request),
  deleteEntry: (id: string) => api.delete<void>(`/api/time-tracking/entries/${id}`),
  /** The running timer; null when none is running (the API answers 204). */
  getTimer: async () => (await api.get<TimeEntry | undefined>('/api/time-tracking/timer')) ?? null,
  startTimer: (request: TimerRequest) => api.post<TimeEntry>('/api/time-tracking/timer/start', request),
  updateTimer: (request: TimerRequest) => api.put<TimeEntry>('/api/time-tracking/timer', request),
  /** Returns the resulting entries: one per day the timer ran on. */
  stopTimer: () => api.post<TimeEntry[]>('/api/time-tracking/timer/stop'),
  getMonth: (year: number, month: number) => api.get<MonthlyWorkTime>(`/api/time-tracking/months/${year}/${month}`),

  /** The signed-in employee's week starting on `monday`. */
  getTimesheetWeek: (monday: string) => api.get<Timesheet>(`/api/timesheets/week/${monday}`),
  submitTimesheet: (monday: string) => api.post<Timesheet>(`/api/timesheets/week/${monday}/submit`),
  getPendingTimesheets: () => api.get<TimesheetSummary[]>('/api/timesheets/pending'),
  getTimesheet: (id: string) => api.get<TimesheetDetail>(`/api/timesheets/${id}`),
  approveTimesheet: (id: string) => api.post<TimesheetDetail>(`/api/timesheets/${id}/approve`),
  rejectTimesheet: (id: string, comment: string) =>
    api.post<TimesheetDetail>(`/api/timesheets/${id}/reject`, { comment }),
}
