import type { SettlementPeriod } from './api'

const monthNames = [
  'Styczeń',
  'Luty',
  'Marzec',
  'Kwiecień',
  'Maj',
  'Czerwiec',
  'Lipiec',
  'Sierpień',
  'Wrzesień',
  'Październik',
  'Listopad',
  'Grudzień',
]

/** The month's name, e.g. "Styczeń" for 1. */
export const monthName = (month: number) => monthNames[month - 1] ?? String(month)

export type PeriodState = 'closed' | 'open' | 'inProgress' | 'notStarted'

/** Where the period stands on `today` (yyyy-mm-dd): only an ended, open period can be closed. */
export function periodState(period: Pick<SettlementPeriod, 'startDate' | 'endDate' | 'closedAt'>, today: string): PeriodState {
  if (period.closedAt !== null) return 'closed'
  if (period.endDate < today) return 'open'
  if (period.startDate <= today) return 'inProgress'
  return 'notStarted'
}

export const periodStateLabels: Record<PeriodState, string> = {
  closed: 'Zamknięty',
  open: 'Do zamknięcia',
  inProgress: 'Trwa',
  notStarted: 'Nierozpoczęty',
}

export const periodStateColors: Record<PeriodState, string> = {
  closed: 'gray',
  open: 'yellow',
  inProgress: 'blue',
  notStarted: 'gray',
}

/** What has to be finished before the period can be closed. */
export function closeBlockers(
  period: Pick<SettlementPeriod, 'pendingTimesheets' | 'runningTimers' | 'pendingAbsenceRequests'>,
): string[] {
  const blockers: string[] = []
  if (period.pendingTimesheets > 0) blockers.push(`Timesheety czekające na decyzję: ${period.pendingTimesheets}`)
  if (period.runningTimers > 0) blockers.push(`Uruchomione timery: ${period.runningTimers}`)
  if (period.pendingAbsenceRequests > 0) {
    blockers.push(`Wnioski o nieobecność czekające na decyzję: ${period.pendingAbsenceRequests}`)
  }
  return blockers
}
