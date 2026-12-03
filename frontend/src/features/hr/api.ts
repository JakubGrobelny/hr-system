import { api } from '../../api/client'
import type { Employee } from '../employees/api'

/** Employee record as managed by HR: the public profile plus the employment period. */
export interface EmployeeRecord extends Employee {
  /** ISO date (yyyy-mm-dd). */
  hireDate: string
  /** ISO date (yyyy-mm-dd); null while the employment has not ended. */
  employmentEndDate: string | null
}

export interface UpdateEmployeeRequest {
  firstName: string
  lastName: string
  hireDate: string
  employmentEndDate: string | null
  teamId: string | null
  positionId: string | null
  managerId: string | null
}

export interface CreateEmployeeRequest extends UpdateEmployeeRequest {
  email: string
}

export const hrKeys = {
  employees: ['hr', 'employees'] as const,
}

export const hrApi = {
  getEmployees: () => api.get<EmployeeRecord[]>('/api/hr/employees'),
  createEmployee: (request: CreateEmployeeRequest) => api.post<EmployeeRecord>('/api/hr/employees', request),
  updateEmployee: (id: string, request: UpdateEmployeeRequest) =>
    api.put<EmployeeRecord>(`/api/hr/employees/${id}`, request),
}
