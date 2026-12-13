import { api, withQuery } from '../../api/client'
import type { Employee, EntityRef } from '../employees/api'
import { timeTrackingKeys } from '../timeTracking/api'

/** Lifecycle of a project; see `projectStatus.ts`. */
export type ProjectStatus = 'Active' | 'Closed' | 'Archived'

export interface Client {
  id: string
  name: string
  /** Projects of the client, archived ones included. */
  projectCount: number
}

/** A row of the project list. */
export interface ProjectSummary {
  id: string
  name: string
  client: EntityRef
  status: ProjectStatus
  owner: EntityRef
  /** Assigned employees, former employees included. */
  memberCount: number
  /** Whether the signed-in user is assigned to the project. */
  isMember: boolean
  /** Whether the signed-in user may change the project (its owner or an administrator). */
  canManage: boolean
}

export interface Project extends Omit<ProjectSummary, 'memberCount'> {
  description: string | null
  createdAt: string
  /** When work on the project ended; null while it is active. */
  closedAt: string | null
  archivedAt: string | null
  /** Sorted by last name. */
  members: Employee[]
}

export interface ProjectSearch {
  status?: ProjectStatus | null
  clientId?: string | null
  /** Only projects the signed-in user owns or is assigned to. */
  mine?: boolean
}

export interface CreateProjectRequest {
  name: string
  description: string | null
  clientId: string
}

export interface UpdateProjectRequest extends CreateProjectRequest {
  ownerId: string
}

export interface SaveClientRequest {
  name: string
}

export const projectKeys = {
  all: ['projects'] as const,
  list: (filters: ProjectSearch) => ['projects', 'list', filters] as const,
  detail: (id: string) => ['projects', id] as const,
}

export const clientKeys = {
  all: ['clients'] as const,
}

/**
 * Project and client changes show in both lists (client names, project counters) and in time
 * tracking (the projects one can register time in, names on entries).
 */
export const projectQueries = [projectKeys.all, clientKeys.all, timeTrackingKeys.all]

export const projectsApi = {
  search: (filters: ProjectSearch) => api.get<ProjectSummary[]>(withQuery('/api/projects', { ...filters })),
  getById: (id: string) => api.get<Project>(`/api/projects/${id}`),
  create: (request: CreateProjectRequest) => api.post<Project>('/api/projects', request),
  update: (id: string, request: UpdateProjectRequest) => api.put<Project>(`/api/projects/${id}`, request),
  changeStatus: (id: string, status: ProjectStatus) => api.put<Project>(`/api/projects/${id}/status`, { status }),
  addMembers: (id: string, employeeIds: string[]) => api.post<Project>(`/api/projects/${id}/members`, { employeeIds }),
  removeMember: (id: string, employeeId: string) => api.delete<void>(`/api/projects/${id}/members/${employeeId}`),
}

export const clientsApi = {
  getAll: () => api.get<Client[]>('/api/clients'),
  create: (request: SaveClientRequest) => api.post<Client>('/api/clients', request),
  update: (id: string, request: SaveClientRequest) => api.put<Client>(`/api/clients/${id}`, request),
  delete: (id: string) => api.delete<void>(`/api/clients/${id}`),
}
