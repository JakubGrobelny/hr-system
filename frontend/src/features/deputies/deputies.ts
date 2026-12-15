import type { DeputyAssignmentStatus } from './api'

export const deputyStatusLabels: Record<DeputyAssignmentStatus, string> = {
  Upcoming: 'Zaplanowane',
  Active: 'Trwa',
  Ended: 'Zakończone',
  Revoked: 'Odwołane',
}

export const deputyStatusColors: Record<DeputyAssignmentStatus, string> = {
  Upcoming: 'blue',
  Active: 'green',
  Ended: 'gray',
  Revoked: 'gray',
}

/**
 * Why the server would refuse an assignment for the period, or null. The dates are yyyy-mm-dd;
 * whether the deputy is employed for the whole period and whether another deputy is assigned
 * then is checked by the server.
 */
export function deputyPeriodProblem({
  startDate,
  endDate,
  today,
}: {
  startDate: string
  endDate: string
  today: string
}): string | null {
  if (startDate < today) return 'Zastępstwo nie może zaczynać się w przeszłości.'
  if (endDate < startDate) return 'Koniec nie może być wcześniejszy niż początek.'
  return null
}
