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
  /**
   * The part of full time the employee works ("etat"), in lowest terms, e.g. 3/4. Their norms and
   * annual leave are proportional to it.
   */
  workingTimeNumerator: number
  workingTimeDenominator: number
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
  workingTimeNumerator: number
  workingTimeDenominator: number
}

/** The most prior seniority the server accepts: 50 years. */
export const maxPriorSeniorityMonths = 600

/**
 * The working time fractions the form offers, largest first. The server accepts any fraction up to
 * 1/16 whose working day is a whole number of minutes.
 */
export const workingTimeFractions: readonly (readonly [number, number])[] = [
  [1, 1],
  [7, 8],
  [4, 5],
  [3, 4],
  [2, 3],
  [3, 5],
  [1, 2],
  [2, 5],
  [3, 8],
  [1, 3],
  [1, 4],
  [1, 5],
  [1, 8],
]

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
