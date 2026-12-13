import type { ProjectStatus } from './api'

export const projectStatuses: readonly ProjectStatus[] = ['Active', 'Closed', 'Archived']

export const projectStatusLabels: Record<ProjectStatus, string> = {
  Active: 'Aktywny',
  Closed: 'Zamknięty',
  Archived: 'Zarchiwizowany',
}

/** Plural labels, for the list filter. */
export const projectStatusFilterLabels: Record<ProjectStatus, string> = {
  Active: 'Aktywne',
  Closed: 'Zamknięte',
  Archived: 'Zarchiwizowane',
}

export const projectStatusColors: Record<ProjectStatus, string> = {
  Active: 'green',
  Closed: 'gray',
  Archived: 'dark',
}

export function isProjectStatus(value: string | null): value is ProjectStatus {
  return projectStatuses.includes(value as ProjectStatus)
}

export interface StatusAction {
  target: ProjectStatus
  label: string
  /** Explains the consequences in the confirmation dialog. */
  description: string
  color: string
}

const close: StatusAction = {
  target: 'Closed',
  label: 'Zamknij projekt',
  description:
    'Członkowie nie będą mogli rejestrować w projekcie nowych wpisów czasu pracy. Projekt można później wznowić.',
  color: 'orange',
}

const archive: StatusAction = {
  target: 'Archived',
  label: 'Archiwizuj',
  description:
    'Zarchiwizowany projekt jest tylko do odczytu: nie można zmieniać jego danych, członków ani wpisów czasu pracy. Jego nazwę można nadać nowemu projektowi tego klienta.',
  color: 'red',
}

/**
 * Status changes allowed from each status; the same lifecycle as ProjectStatus on the server:
 * Active ⇄ Closed, Active/Closed → Archived, Archived → Closed.
 */
export function statusActions(status: ProjectStatus): StatusAction[] {
  switch (status) {
    case 'Active':
      return [close, archive]
    case 'Closed':
      return [
        {
          target: 'Active',
          label: 'Wznów projekt',
          description: 'Członkowie znów będą mogli rejestrować w projekcie czas pracy.',
          color: 'green',
        },
        archive,
      ]
    case 'Archived':
      return [
        {
          target: 'Closed',
          label: 'Przywróć z archiwum',
          description: 'Projekt wróci na listę zamkniętych projektów i będzie można go edytować.',
          color: 'blue',
        },
      ]
  }
}
