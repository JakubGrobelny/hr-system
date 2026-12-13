/**
 * Formats an ISO date (yyyy-mm-dd, as sent by the API for DateOnly values) the Polish way
 * (dd.mm.yyyy). The string is not passed through Date, which would shift it by the time zone.
 */
export function formatDate(isoDate: string | null | undefined): string {
  if (!isoDate) return '—'
  const [year, month, day] = isoDate.split('-')
  return `${day}.${month}.${year}`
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
