import { api } from '../../api/client'
import type { EntityRef } from '../employees/api'

export type NotificationType = 'TimesheetSubmitted' | 'TimesheetApproved' | 'TimesheetRejected'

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
