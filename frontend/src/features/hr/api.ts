import { api } from '../../api/client'
import type { Employee } from '../employees/api'

/** Employee record as managed by HR: the public profile plus the employment period. */
export interface EmployeeRecord extends Employee {
  /** ISO date (yyyy-mm-dd). */
  hireDate: string
  /** ISO date (yyyy-mm-dd); null while the employment has not ended. */
  employmentEndDate: string | null
  /**
   * Seniority from before the hire date (earlier employers, schooling – art. 155 of the Labour
   * Code), in months; with 10 years of seniority the annual leave is 26 days instead of 20.
   */
  priorSeniorityMonths: number
  /** The employee's first job: in the year of hire the leave accrues month by month (art. 153). */
  isFirstJob: boolean
}

export interface UpdateEmployeeRequest {
  firstName: string
  lastName: string
  hireDate: string
  employmentEndDate: string | null
  teamId: string | null
  positionId: string | null
  managerId: string | null
  priorSeniorityMonths: number
  isFirstJob: boolean
}

/** The most prior seniority the server accepts: 50 years. */
export const maxPriorSeniorityMonths = 600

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
