import type { AbsenceRequestStatus, AbsenceType, LeaveBalance, LeaveEntitlementBasis } from './api'

/** In the order the request form offers them. */
export const absenceTypes: readonly AbsenceType[] = [
  'AnnualLeave',
  'OnDemandLeave',
  'ChildCareLeave',
  'OccasionalLeave',
  'UnpaidLeave',
  'SickLeave',
]

export const absenceTypeLabels: Record<AbsenceType, string> = {
  AnnualLeave: 'Urlop wypoczynkowy',
  OnDemandLeave: 'Urlop na żądanie',
  ChildCareLeave: 'Opieka nad dzieckiem',
  OccasionalLeave: 'Urlop okolicznościowy',
  UnpaidLeave: 'Urlop bezpłatny',
  SickLeave: 'Zwolnienie lekarskie',
}

/** Mantine colors of the types in the absence calendar. */
export const absenceTypeColors: Record<AbsenceType, string> = {
  AnnualLeave: 'blue',
  OnDemandLeave: 'indigo',
  ChildCareLeave: 'grape',
  OccasionalLeave: 'teal',
  UnpaidLeave: 'orange',
  SickLeave: 'red',
}

/** The color of an absence whose type the signed-in user may not see. */
export const hiddenAbsenceColor = 'gray'

/** What the request form says about each type. */
export const absenceTypeHints: Record<AbsenceType, string> = {
  AnnualLeave: 'Pomniejsza roczny limit urlopu.',
  OnDemandLeave:
    'Część urlopu wypoczynkowego: do 4 dni w roku, zgłaszana najpóźniej w dniu rozpoczęcia (art. 167² Kodeksu pracy).',
  ChildCareLeave: 'Zwolnienie od pracy na opiekę nad dzieckiem do lat 14: 2 dni w roku (art. 188 Kodeksu pracy).',
  OccasionalLeave: 'Np. ślub, narodziny dziecka, pogrzeb członka rodziny. Nie pomniejsza limitu urlopu.',
  UnpaidLeave: 'Nie pomniejsza limitu urlopu.',
  SickLeave: 'Zgłoszenie zwolnienia lekarskiego (L4). Nie pomniejsza limitu urlopu.',
}

export const absenceStatusLabels: Record<AbsenceRequestStatus, string> = {
  Pending: 'Oczekuje na decyzję',
  Approved: 'Zatwierdzony',
  Rejected: 'Odrzucony',
  Cancelled: 'Wycofany',
}

export const absenceStatusColors: Record<AbsenceRequestStatus, string> = {
  Pending: 'yellow',
  Approved: 'green',
  Rejected: 'red',
  Cancelled: 'gray',
}

export const entitlementBasisLabels: Record<LeaveEntitlementBasis, string> = {
  Full: 'Pełny wymiar',
  Prorated: 'Proporcjonalnie do okresu zatrudnienia w roku',
  Accruing: 'Pierwsza praca: urlop nabywany z każdym przepracowanym miesiącem',
  NotEmployed: 'Brak zatrudnienia w tym roku',
}

/** Whether the type takes days of the annual leave. */
export const usesAnnualLeave = (type: AbsenceType) => type === 'AnnualLeave' || type === 'OnDemandLeave'

/** "1 dzień", "2 dni", "-3 dni". */
export const formatDays = (days: number) => `${days} ${Math.abs(days) === 1 ? 'dzień' : 'dni'}`

/** The minutes of a full-time working day, and of a day of leave (art. 154² §2). */
export const minutesPerFullDay = 480

/** "80 h", "26 h 40 min", "-1 h 30 min". */
export function formatHours(minutes: number): string {
  const sign = minutes < 0 ? '-' : ''
  const absolute = Math.abs(minutes)
  const hours = Math.floor(absolute / 60)
  const rest = absolute % 60
  return rest === 0 ? `${sign}${hours} h` : `${sign}${hours} h ${rest} min`
}

/**
 * Leave as the days off it gives an employee whose working day is `dailyMinutes`: "20 dni",
 * "6,5 dnia".
 */
export function formatDaysOff(minutes: number, dailyMinutes: number): string {
  if (minutes % dailyMinutes === 0) return formatDays(minutes / dailyMinutes)
  return `${(minutes / dailyMinutes).toLocaleString('pl-PL', { maximumFractionDigits: 1 })} dnia`
}

/** Leave in hours and in the employee's days off: "80 h (20 dni)". */
export const formatLeave = (minutes: number, dailyMinutes: number) =>
  `${formatHours(minutes)} (${formatDaysOff(minutes, dailyMinutes)})`

/** "pełny etat", "1/2 etatu". */
export const formatWorkingTime = (numerator: number, denominator: number) =>
  numerator === denominator ? 'pełny etat' : `${numerator}/${denominator} etatu`

/**
 * Why the server would refuse a request for the period, or null. Checks what the form knows
 * without asking the server; the dates are yyyy-mm-dd.
 */
export function periodProblem({
  type,
  startDate,
  endDate,
  today,
}: {
  type: AbsenceType | null
  startDate: string
  endDate: string
  today: string
}): string | null {
  if (endDate < startDate) return 'Koniec nie może być wcześniejszy niż początek.'
  if (startDate.slice(0, 4) !== endDate.slice(0, 4)) {
    return 'Wniosek obejmuje dni jednego roku kalendarzowego. Na przełomie lat złóż dwa wnioski.'
  }
  if (type === 'OnDemandLeave' && startDate < today) {
    return 'Urlop na żądanie zgłasza się najpóźniej w pierwszym dniu urlopu.'
  }
  return null
}

export interface LimitCheck {
  message: string
  /** The request does not fit the limit as it stands today. */
  exceeded: boolean
}

/**
 * How a request of `workingDays` days of `type` fits the limits of its year, or null for types
 * without a limit. Annual leave is counted in hours: each day takes the employee's working day.
 * The balance is as of today; the server decides, also for leave that is still to accrue by the
 * request's start.
 */
export function limitCheck(type: AbsenceType, workingDays: number, balance: LeaveBalance): LimitCheck | null {
  const { year } = balance
  if (type === 'ChildCareLeave') {
    return {
      message: `Opieka nad dzieckiem w ${year} r.: wykorzystano ${balance.childCareDays} z ${balance.childCareLimit} dni.`,
      exceeded: balance.childCareDays + workingDays > balance.childCareLimit,
    }
  }
  if (!usesAnnualLeave(type)) return null

  if (type === 'OnDemandLeave' && balance.onDemandDays + workingDays > balance.onDemandLimit) {
    return {
      message: `Urlop na żądanie w ${year} r.: wykorzystano ${balance.onDemandDays} z ${balance.onDemandLimit} dni.`,
      exceeded: true,
    }
  }
  const { remainingMinutes, dailyMinutes } = balance
  const after = remainingMinutes - workingDays * dailyMinutes
  return after < 0
    ? {
        message:
          `Wniosek przekracza o ${formatLeave(-after, dailyMinutes)} urlop pozostały w ${year} r.: ` +
          `${formatLeave(remainingMinutes, dailyMinutes)}.`,
        exceeded: true,
      }
    : { message: `Urlop pozostały w ${year} r. po tym wniosku: ${formatLeave(after, dailyMinutes)}.`, exceeded: false }
}
