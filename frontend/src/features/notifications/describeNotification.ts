import { timesheetApprovalPath } from '../approvals/paths'
import { weekPath } from '../timeTracking/paths'
import { formatWeekRange } from '../timeTracking/week'
import type { AppNotification } from './api'

export interface NotificationView {
  title: string
  message: string
  /** Where clicking the notification leads. */
  link: string
}

/** The text and link of a notification; the server sends only its type and the record it is about. */
export function describeNotification(notification: AppNotification): NotificationView {
  const { type, actor, timesheet } = notification
  if (!timesheet) return { title: 'Powiadomienie', message: actor.name, link: '/' }

  const week = `Tydzień ${formatWeekRange(timesheet.weekStart)}`
  switch (type) {
    case 'TimesheetSubmitted':
      return {
        title: 'Timesheet do zatwierdzenia',
        message: `${actor.name} · ${week}`,
        link: timesheetApprovalPath(timesheet.id),
      }
    case 'TimesheetApproved':
      return {
        title: 'Timesheet zatwierdzony',
        message: `${week} · ${actor.name}`,
        link: weekPath(timesheet.weekStart),
      }
    case 'TimesheetRejected':
      return {
        title: 'Timesheet odrzucony – wymaga poprawek',
        message: `${week} · ${actor.name}`,
        link: weekPath(timesheet.weekStart),
      }
  }
}
