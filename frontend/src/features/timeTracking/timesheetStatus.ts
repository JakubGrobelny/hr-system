import type { TimesheetStatus } from './api'
import { addDays } from './week'

export const timesheetStatusLabels: Record<TimesheetStatus, string> = {
  Submitted: 'Oczekuje na zatwierdzenie',
  Approved: 'Zatwierdzony',
  Rejected: 'Odrzucony',
}

export const timesheetStatusColors: Record<TimesheetStatus, string> = {
  Submitted: 'yellow',
  Approved: 'green',
  Rejected: 'red',
}

/** What a status change in the history means, e.g. "Odrzucono". */
export const timesheetHistoryLabels: Record<TimesheetStatus, string> = {
  Submitted: 'Wysłano do zatwierdzenia',
  Approved: 'Zatwierdzono',
  Rejected: 'Odrzucono',
}

/** Entries of a submitted or approved week cannot be changed. */
export const isWeekLocked = (status: TimesheetStatus | null | undefined) =>
  status === 'Submitted' || status === 'Approved'

export type SubmitAvailability =
  | { kind: 'hidden' }
  | { kind: 'blocked'; reason: string }
  | { kind: 'available'; resubmit: boolean }

/**
 * Whether the week starting on `monday` can be submitted, with the same rules as the server: not
 * while it waits for a decision or is approved, not once the whole week lies in closed settlement
 * periods, not for a future week, and not while a timer started in or before the week runs
 * (stopping it would still add time to the week).
 */
export function submitAvailability({
  monday,
  currentMonday,
  status,
  weekClosed,
  runningTimerDate,
}: {
  monday: string
  currentMonday: string
  status: TimesheetStatus | null
  /** Both Monday and Sunday lie in closed settlement periods. */
  weekClosed: boolean
  runningTimerDate: string | null
}): SubmitAvailability {
  if (isWeekLocked(status)) return { kind: 'hidden' }
  if (weekClosed) return { kind: 'blocked', reason: 'Okres rozliczeniowy tego tygodnia jest zamknięty.' }
  if (monday > currentMonday) return { kind: 'blocked', reason: 'Nie można wysłać timesheetu za przyszły tydzień.' }
  if (runningTimerDate !== null && runningTimerDate <= addDays(monday, 6)) {
    return { kind: 'blocked', reason: 'Zatrzymaj timer przed wysłaniem timesheetu.' }
  }
  return { kind: 'available', resubmit: status === 'Rejected' }
}
