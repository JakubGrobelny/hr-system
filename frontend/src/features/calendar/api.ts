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

export const calendarKeys = {
  all: ['calendar'] as const,
  days: (from: string, to: string) => ['calendar', 'days', from, to] as const,
}

export const calendarApi = {
  getDays: (from: string, to: string) => api.get<CalendarDay[]>(withQuery('/api/calendar/days', { from, to })),
}

const byDate = (days: CalendarDay[]): ReadonlyMap<string, CalendarDay> => new Map(days.map((day) => [day.date, day]))

/** The days from `from` to `to` (inclusive, yyyy-mm-dd), by date. */
export function useCalendarDays(from: string, to: string) {
  return useQuery({ queryKey: calendarKeys.days(from, to), queryFn: () => calendarApi.getDays(from, to), select: byDate })
}
