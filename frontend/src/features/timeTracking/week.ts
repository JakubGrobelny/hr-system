/**
 * Calendar helpers for the timesheet. Dates are ISO strings (yyyy-mm-dd), as the API sends them;
 * the arithmetic runs in UTC so the browser's time zone and DST changes cannot shift a day.
 * Weeks start on Monday.
 */

import type { TimeEntry } from './api'

const businessDateFormat = new Intl.DateTimeFormat('en-CA', {
  timeZone: 'Europe/Warsaw',
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
})

/** Today's date in the company's time zone (Europe/Warsaw), the one the server uses. */
export function businessToday(now: Date = new Date()): string {
  return businessDateFormat.format(now)
}

function toUtcDate(isoDate: string): Date {
  return new Date(`${isoDate}T00:00:00Z`)
}

export function isIsoDate(value: string | null): value is string {
  return value !== null && /^\d{4}-\d{2}-\d{2}$/.test(value) && !Number.isNaN(toUtcDate(value).getTime())
}

export function addDays(isoDate: string, days: number): string {
  const date = toUtcDate(isoDate)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}

/** Monday of the week the date falls in. */
export function startOfWeek(isoDate: string): string {
  const dayOfWeek = (toUtcDate(isoDate).getUTCDay() + 6) % 7 // Monday = 0
  return addDays(isoDate, -dayOfWeek)
}

/** The seven dates of the week starting on `monday`. */
export function weekDays(monday: string): string[] {
  return Array.from({ length: 7 }, (_, index) => addDays(monday, index))
}

const dayNames = ['Poniedziałek', 'Wtorek', 'Środa', 'Czwartek', 'Piątek', 'Sobota', 'Niedziela']

export function dayName(isoDate: string): string {
  return dayNames[(toUtcDate(isoDate).getUTCDay() + 6) % 7]
}

/** E.g. "7–13.12.2026", "28.12.2026–3.01.2027". */
export function formatWeekRange(monday: string): string {
  const [startYear, startMonth, startDay] = monday.split('-')
  const [endYear, endMonth, endDay] = addDays(monday, 6).split('-')
  const end = `${Number(endDay)}.${endMonth}.${endYear}`
  if (startYear !== endYear) return `${Number(startDay)}.${startMonth}.${startYear}–${end}`
  if (startMonth !== endMonth) return `${Number(startDay)}.${startMonth}–${end}`
  return `${Number(startDay)}–${end}`
}

/** "09:00:00" → "09:00". An entry's end of 00:00 is midnight at the end of its day, shown as 24:00. */
export function formatTime(time: string, isEnd = false): string {
  const hoursAndMinutes = time.slice(0, 5)
  return isEnd && hoursAndMinutes === '00:00' ? '24:00' : hoursAndMinutes
}

/** E.g. "09:00–12:30"; "09:00–…" while the timer runs. */
export const timeRange = (entry: TimeEntry) =>
  `${formatTime(entry.startTime)}–${entry.endTime ? formatTime(entry.endTime, true) : '…'}`

/** Total seconds of the finished entries; a running timer is not counted. */
export const sumDurations = (entries: readonly TimeEntry[]) =>
  entries.reduce((total, entry) => total + (entry.durationSeconds ?? 0), 0)

const minutesPerDay = 24 * 60

function toMinutes(time: string): number {
  const [hours, minutes] = time.split(':').map(Number)
  return hours * 60 + minutes
}

function fromMinutes(minutes: number): string {
  const pad = (value: number) => String(value).padStart(2, '0')
  const ofDay = minutes % minutesPerDay
  return `${pad(Math.floor(ofDay / 60))}:${pad(ofDay % 60)}`
}

/**
 * Start and end (HH:mm) proposed for a new entry of a day: the hour after the day's last entry,
 * or 09:00–10:00 when the day is empty or already ends at midnight. An end of 00:00 is midnight.
 */
export function suggestEntryTimes(endTimes: readonly string[]): { startTime: string; endTime: string } {
  const ends = endTimes.map((time) => (time.startsWith('00:00') ? minutesPerDay : toMinutes(time)))
  const latest = Math.max(0, ...ends)
  if (latest === 0 || latest === minutesPerDay) return { startTime: '09:00', endTime: '10:00' }
  return { startTime: fromMinutes(latest), endTime: fromMinutes(Math.min(latest + 60, minutesPerDay)) }
}

/** Hours and minutes, e.g. 12600 → "3:30"; seconds are dropped. */
export function formatDuration(seconds: number): string {
  const totalMinutes = Math.floor(seconds / 60)
  return `${Math.floor(totalMinutes / 60)}:${String(totalMinutes % 60).padStart(2, '0')}`
}

/** For the running timer, e.g. 5025 → "1:23:45". */
export function formatElapsed(seconds: number): string {
  const whole = Math.max(0, Math.floor(seconds))
  const pad = (value: number) => String(value).padStart(2, '0')
  return `${Math.floor(whole / 3600)}:${pad(Math.floor(whole / 60) % 60)}:${pad(whole % 60)}`
}
