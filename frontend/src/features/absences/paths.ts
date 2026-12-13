/** The signed-in employee's absences page, showing `year` (default: the current one). */
export const absencesPath = (year?: number) => (year === undefined ? '/absences' : `/absences?year=${year}`)
