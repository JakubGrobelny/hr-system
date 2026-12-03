/**
 * Formats an ISO date (yyyy-mm-dd, as sent by the API for DateOnly values) the Polish way
 * (dd.mm.yyyy). The string is not passed through Date, which would shift it by the time zone.
 */
export function formatDate(isoDate: string | null | undefined): string {
  if (!isoDate) return '—'
  const [year, month, day] = isoDate.split('-')
  return `${day}.${month}.${year}`
}

/** Today's date as yyyy-mm-dd in the browser's time zone, e.g. for date input defaults. */
export function todayIsoDate(now: Date = new Date()): string {
  const pad = (value: number) => String(value).padStart(2, '0')
  return `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`
}
