import { useQuery } from '@tanstack/react-query'
import { api, withQuery } from '../../api/client'
import type { EntityRef } from '../employees/api'

/** Where an assignment stands today; computed by the server. */
export type DeputyAssignmentStatus = 'Upcoming' | 'Active' | 'Ended' | 'Revoked'

/**
 * A deputy standing in for a manager (the principal) in a period: on those days the deputy decides on
 * the timesheets and absence requests of the principal's direct reports. The principal keeps their rights.
 */
export interface DeputyAssignment {
  id: string
  principal: EntityRef
  deputy: EntityRef
  /** yyyy-mm-dd, both days included. */
  startDate: string
  endDate: string
  status: DeputyAssignmentStatus
  /** The principal, or the HR employee who assigned the deputy. */
  createdBy: EntityRef
  createdAt: string
  revokedAt: string | null
  revokedBy: EntityRef | null
  /** Whether the signed-in user can revoke it now: the principal or HR, until it ends. */
  canRevoke: boolean
}

/** The signed-in user's assignments that have not ended or been revoked. */
export interface MyDeputies {
  /** Whether the user has direct reports, i.e. a deputy would decide on something. */
  canAssign: boolean
  /** Deputies standing in for the user. */
  asPrincipal: DeputyAssignment[]
  /** People the user stands in for. */
  asDeputy: DeputyAssignment[]
}

export interface CreateDeputyAssignment {
  /** Whom the deputy stands in for; the signed-in user if null. Only HR may name someone else. */
  principalId: string | null
  deputyId: string
  startDate: string
  endDate: string
}

export const deputyKeys = {
  all: ['deputies'] as const,
  mine: ['deputies', 'mine'] as const,
  list: (includePast: boolean) => ['deputies', 'list', includePast] as const,
}

export const deputiesApi = {
  getMine: () => api.get<MyDeputies>('/api/deputies'),
  create: (request: CreateDeputyAssignment) => api.post<DeputyAssignment>('/api/deputies', request),
  revoke: (id: string) => api.post<DeputyAssignment>(`/api/deputies/${id}/revoke`),
  /** For HR: current and upcoming assignments, with `includePast` also ended and revoked ones. */
  getAll: (includePast: boolean) =>
    api.get<DeputyAssignment[]>(withQuery('/api/hr/deputies', { includePast })),
}

/** The signed-in user's deputies and the people they stand in for. */
export function useMyDeputies() {
  return useQuery({ queryKey: deputyKeys.mine, queryFn: deputiesApi.getMine })
}
