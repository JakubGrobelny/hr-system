import { api, withQuery } from '../../api/client'

/** Reference to another entity: its id and display name. */
export interface EntityRef {
  id: string
  name: string
}

/** Basic employee profile, visible to every signed-in user. */
export interface Employee {
  id: string
  firstName: string
  lastName: string
  email: string
  /** False once the last day of employment has passed. */
  isActive: boolean
  team: EntityRef | null
  position: EntityRef | null
  manager: EntityRef | null
}

export interface EmployeeSearch {
  search?: string
  teamId?: string | null
  positionId?: string | null
  managerId?: string | null
  includeFormer?: boolean
}

export const employeeKeys = {
  all: ['employees'] as const,
  me: ['employees', 'me'] as const,
  detail: (id: string) => ['employees', id] as const,
  search: (filters: EmployeeSearch) => ['employees', 'search', filters] as const,
}

export const employeesApi = {
  getMe: () => api.get<Employee>('/api/employees/me'),
  getById: (id: string) => api.get<Employee>(`/api/employees/${id}`),
  search: (filters: EmployeeSearch) => api.get<Employee[]>(withQuery('/api/employees', { ...filters })),
}

export function fullName(employee: Pick<Employee, 'firstName' | 'lastName'>): string {
  return `${employee.firstName} ${employee.lastName}`
}
