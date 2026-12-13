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
  /** False for entries of an archived project. */
  isEditable: boolean
  isRunning: boolean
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

export const timeTrackingKeys = {
  all: ['timeTracking'] as const,
  projects: ['timeTracking', 'projects'] as const,
  entries: (from: string, to: string) => ['timeTracking', 'entries', from, to] as const,
  timer: ['timeTracking', 'timer'] as const,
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
}
