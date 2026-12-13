import type { ComboboxItem, ComboboxItemGroup } from '@mantine/core'
import type { EntityRef } from '../employees/api'
import type { TimeTrackingProject } from './api'

/**
 * Options of a project select, grouped by client and sorted by name. `current` is the project
 * of an entry being edited: it stays selectable after the project is closed, so that the form
 * does not change it silently.
 */
export function projectOptions(
  projects: readonly TimeTrackingProject[],
  current?: { project: EntityRef; client: EntityRef },
): ComboboxItemGroup<ComboboxItem, string>[] {
  const all =
    current && !projects.some((project) => project.id === current.project.id)
      ? [...projects, { ...current.project, client: current.client }]
      : projects

  const byClient = new Map<string, ComboboxItem[]>()
  for (const project of all) {
    const items = byClient.get(project.client.name) ?? []
    items.push({ value: project.id, label: project.name })
    byClient.set(project.client.name, items)
  }

  const compare = (a: string, b: string) => a.localeCompare(b, 'pl')
  return [...byClient]
    .sort(([a], [b]) => compare(a, b))
    .map(([group, items]) => ({ group, items: items.sort((a, b) => compare(a.label, b.label)) }))
}
