/**
 * Formats an ISO date (yyyy-mm-dd, as sent by the API for DateOnly values) the Polish way
 * (dd.mm.yyyy). The string is not passed through Date, which would shift it by the time zone.
 */
export function formatDate(isoDate: string | null | undefined): string {
  if (!isoDate) return '—'
  const [year, month, day] = isoDate.split('-')
  return `${day}.${month}.${year}`
}

/**
 * Formats a period of ISO dates (both inclusive) compactly, without repeating the year or month
 * the two days share: "7–13.12.2026", "30.11–6.12.2026", "28.12.2026–3.01.2027"; a single day as
 * "7.12.2026".
 */
export function formatDateRange(start: string, end: string): string {
  const [startYear, startMonth, startDay] = start.split('-')
  const [endYear, endMonth, endDay] = end.split('-')
  const last = `${Number(endDay)}.${endMonth}.${endYear}`
  if (start === end) return last
  if (startYear !== endYear) return `${Number(startDay)}.${startMonth}.${startYear}–${last}`
  if (startMonth !== endMonth) return `${Number(startDay)}.${startMonth}–${last}`
  return `${Number(startDay)}–${last}`
}

const dateInBusinessTimeZone = new Intl.DateTimeFormat('pl-PL', {
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  timeZone: 'Europe/Warsaw',
})

/**
 * Formats the calendar day of a timestamp (ISO 8601 with an offset, as sent by the API for
 * DateTimeOffset values) as dd.mm.yyyy. The day is taken in the company's time zone, like on the
 * server.
 */
export function formatTimestampDate(timestamp: string | null | undefined): string {
  return timestamp ? dateInBusinessTimeZone.format(new Date(timestamp)) : '—'
}

const timestampInBusinessTimeZone = new Intl.DateTimeFormat('pl-PL', {
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
  timeZone: 'Europe/Warsaw',
})

/** Formats a timestamp as "dd.mm.yyyy, HH:mm" in the company's time zone. */
export function formatTimestamp(timestamp: string | null | undefined): string {
  return timestamp ? timestampInBusinessTimeZone.format(new Date(timestamp)) : '—'
}

/** Today's date as yyyy-mm-dd in the browser's time zone, e.g. for date input defaults. */
export function todayIsoDate(now: Date = new Date()): string {
  const pad = (value: number) => String(value).padStart(2, '0')
  return `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`
}
