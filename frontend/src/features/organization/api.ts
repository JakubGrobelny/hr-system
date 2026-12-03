import { api } from '../../api/client'

export interface Team {
  id: string
  name: string
  description: string | null
  /** Current (not former) employees in the team. */
  memberCount: number
}

export interface Position {
  id: string
  name: string
  /** Current (not former) employees in the position. */
  employeeCount: number
}

export interface SaveTeamRequest {
  name: string
  description: string | null
}

export interface SavePositionRequest {
  name: string
}

export const organizationKeys = {
  teams: ['teams'] as const,
  positions: ['positions'] as const,
}

export const organizationApi = {
  getTeams: () => api.get<Team[]>('/api/teams'),
  createTeam: (request: SaveTeamRequest) => api.post<Team>('/api/teams', request),
  updateTeam: (id: string, request: SaveTeamRequest) => api.put<Team>(`/api/teams/${id}`, request),
  deleteTeam: (id: string) => api.delete<void>(`/api/teams/${id}`),

  getPositions: () => api.get<Position[]>('/api/positions'),
  createPosition: (request: SavePositionRequest) => api.post<Position>('/api/positions', request),
  updatePosition: (id: string, request: SavePositionRequest) => api.put<Position>(`/api/positions/${id}`, request),
  deletePosition: (id: string) => api.delete<void>(`/api/positions/${id}`),
}
