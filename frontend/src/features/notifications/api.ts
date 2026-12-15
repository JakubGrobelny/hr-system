import { api } from '../../api/client'
import type { AbsenceType } from '../absences/api'
import type { EntityRef } from '../employees/api'

export type NotificationType =
  | 'TimesheetSubmitted'
  | 'TimesheetApproved'
  | 'TimesheetRejected'
  | 'AbsenceRequested'
  | 'AbsenceApproved'
  | 'AbsenceRejected'
  | 'AbsenceCancelled'
  | 'DeputyAssigned'
  | 'DeputyRevoked'

/** Named so it does not clash with the browser's Notification. */
export interface AppNotification {
  id: string
  type: NotificationType
  createdAt: string
  isRead: boolean
  /** Who caused it, e.g. the employee who submitted a timesheet. */
  actor: EntityRef
  /** For timesheet notifications. */
  timesheet: { id: string; weekStart: string; employee: EntityRef } | null
  /** For absence notifications. */
  absenceRequest: {
    id: string
    type: AbsenceType
    startDate: string
    endDate: string
    employee: EntityRef
  } | null
  /** For deputy notifications, which go to the deputy and, when HR acted, to the principal. */
  deputyAssignment: {
    id: string
    principal: EntityRef
    deputy: EntityRef
    startDate: string
    endDate: string
  } | null
}

export interface NotificationList {
  /** The newest notifications, read or not. */
  items: AppNotification[]
  unreadCount: number
}

export const notificationKeys = {
  all: ['notifications'] as const,
}

export const notificationsApi = {
  get: () => api.get<NotificationList>('/api/notifications'),
  markRead: (id: string) => api.post<void>(`/api/notifications/${id}/read`),
  markAllRead: () => api.post<void>('/api/notifications/read-all'),
}
