export function profilePath(employeeId: string): string {
  return `/organization/employees/${employeeId}`
}

/** Employee directory filtered to the members of a team. */
export function teamMembersPath(teamId: string): string {
  return `/organization?teamId=${teamId}`
}
