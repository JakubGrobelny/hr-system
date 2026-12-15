import type { CSSProperties } from 'react'
import { formatDateRange } from '../../format'
import { absenceTypeColors, absenceTypeLabels, hiddenAbsenceColor } from '../absences/absenceTypes'
import type { AbsenceCalendarEntry, AbsenceType } from '../absences/api'

/** What an absence is called: its type, or only that the employee is away. */
export const absenceLabel = (type: AbsenceType | null) => (type ? absenceTypeLabels[type] : 'Nieobecność')

/** "Urlop wypoczynkowy, 14–18.12.2026 (oczekuje na decyzję)". */
export const describeAbsence = ({ type, startDate, endDate, status }: AbsenceCalendarEntry) =>
  `${absenceLabel(type)}, ${formatDateRange(startDate, endDate)}${status === 'Pending' ? ' (oczekuje na decyzję)' : ''}`

/**
 * The look of an absence: the type's color (gray when it is hidden), filled when approved, light
 * with a dashed edge while it waits for a decision.
 */
export function absenceStyle(type: AbsenceType | null, status: AbsenceCalendarEntry['status']): CSSProperties {
  const color = type ? absenceTypeColors[type] : hiddenAbsenceColor
  return status === 'Pending'
    ? {
        background: `var(--mantine-color-${color}-light)`,
        borderColor: `var(--mantine-color-${color}-filled)`,
        borderStyle: 'dashed',
        borderWidth: 1,
      }
    : {
        background: `var(--mantine-color-${color}-filled)`,
        borderColor: `var(--mantine-color-${color}-filled)`,
        borderStyle: 'solid',
        borderWidth: 1,
      }
}
