import { formatDateRange } from '../../format'
import { absenceTypeLabels } from '../absences/absenceTypes'
import { absencesPath } from '../absences/paths'
import { absenceApprovalPath, approvalsPath, timesheetApprovalPath } from '../approvals/paths'
import { weekPath } from '../timeTracking/paths'
import { formatWeekRange } from '../timeTracking/week'
import type { AppNotification } from './api'

export interface NotificationView {
  title: string
  message: string
  /** Where clicking the notification leads. */
  link: string
}

const fallback = (notification: AppNotification): NotificationView => ({
  title: 'Powiadomienie',
  message: notification.actor.name,
  link: '/',
})

/** The text and link of a notification; the server sends only its type and the record it is about. */
export function describeNotification(notification: AppNotification): NotificationView {
  const { type, actor, timesheet, absenceRequest, deputyAssignment } = notification

  switch (type) {
    case 'TimesheetSubmitted':
    case 'TimesheetApproved':
    case 'TimesheetRejected': {
      if (!timesheet) return fallback(notification)
      const week = `Tydzień ${formatWeekRange(timesheet.weekStart)}`
      if (type === 'TimesheetSubmitted') {
        return {
          title: 'Timesheet do zatwierdzenia',
          message: `${actor.name} · ${week}`,
          link: timesheetApprovalPath(timesheet.id),
        }
      }
      return {
        title: type === 'TimesheetApproved' ? 'Timesheet zatwierdzony' : 'Timesheet odrzucony – wymaga poprawek',
        message: `${week} · ${actor.name}`,
        link: weekPath(timesheet.weekStart),
      }
    }

    case 'AbsenceRequested':
    case 'AbsenceCancelled':
    case 'AbsenceApproved':
    case 'AbsenceRejected': {
      if (!absenceRequest) return fallback(notification)
      const { type: absenceType, startDate, endDate } = absenceRequest
      const absence = `${absenceTypeLabels[absenceType]} ${formatDateRange(startDate, endDate)}`
      // The approver hears about requests of their people, the employee about decisions on their own.
      if (type === 'AbsenceRequested' || type === 'AbsenceCancelled') {
        return {
          title: type === 'AbsenceRequested' ? 'Wniosek o nieobecność do rozpatrzenia' : 'Nieobecność wycofana',
          message: `${actor.name} · ${absence}`,
          link: absenceApprovalPath(absenceRequest.id),
        }
      }
      return {
        title: type === 'AbsenceApproved' ? 'Wniosek o nieobecność zatwierdzony' : 'Wniosek o nieobecność odrzucony',
        message: `${absence} · ${actor.name}`,
        link: absencesPath(Number(startDate.slice(0, 4))),
      }
    }

    case 'DeputyAssigned':
    case 'DeputyRevoked': {
      if (!deputyAssignment) return fallback(notification)
      // Read by the deputy and by the principal, so it names both; the approvals page lists the assignments.
      const { principal, deputy, startDate, endDate } = deputyAssignment
      return {
        title: type === 'DeputyAssigned' ? 'Wyznaczono zastępstwo' : 'Odwołano zastępstwo',
        message: `Przełożony: ${principal.name} · zastępca: ${deputy.name} · ${formatDateRange(startDate, endDate)}`,
        link: approvalsPath,
      }
    }
  }
}
