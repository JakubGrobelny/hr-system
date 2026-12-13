import { useQuery } from '@tanstack/react-query'
import { api, withQuery } from '../../api/client'

/** A day of the company calendar. */
export interface CalendarDay {
  /** yyyy-mm-dd */
  date: string
  /** Monday to Friday and not a public holiday. */
  isWorkingDay: boolean
  /** The name of the public holiday on the day. */
  holiday: string | null
  /** The day's settlement period is closed: its time entries cannot change. */
  isPeriodClosed: boolean
}

/** The years the server's calendar supports: settlement periods and leave exist only in them. */
export const firstYear = 1990
export const lastYear = 2100

export const calendarKeys = {
  all: ['calendar'] as const,
  days: (from: string, to: string) => ['calendar', 'days', from, to] as const,
}

export const calendarApi = {
  getDays: (from: string, to: string) => api.get<CalendarDay[]>(withQuery('/api/calendar/days', { from, to })),
}

const byDate = (days: CalendarDay[]): ReadonlyMap<string, CalendarDay> => new Map(days.map((day) => [day.date, day]))

/**
 * The days from `from` to `to` (inclusive, yyyy-mm-dd, at most 366 days), by date. Not loaded
 * while `enabled` is false, e.g. until a form has a valid period.
 */
export function useCalendarDays(from: string, to: string, { enabled = true }: { enabled?: boolean } = {}) {
  return useQuery({
    queryKey: calendarKeys.days(from, to),
    queryFn: () => calendarApi.getDays(from, to),
    select: byDate,
    enabled,
  })
}
