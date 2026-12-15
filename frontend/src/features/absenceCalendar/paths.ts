/** The absence calendar, showing the signed-in user's team in the current month. */
export const absenceCalendarPath = '/absence-calendar'

/** The absence calendar of a team's month (yyyy-mm). */
export const teamMonthPath = (teamId: string, month: string) => `/absence-calendar?team=${teamId}&month=${month}`
