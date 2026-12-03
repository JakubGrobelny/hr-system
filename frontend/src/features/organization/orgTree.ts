import type { Employee } from '../employees/api'

export interface OrgNode {
  employee: Employee
  reports: OrgNode[]
}

const collator = new Intl.Collator('pl')

function compareByName(a: OrgNode, b: OrgNode): number {
  return (
    collator.compare(a.employee.lastName, b.employee.lastName) ||
    collator.compare(a.employee.firstName, b.employee.firstName)
  )
}

/**
 * Builds the reporting hierarchy from a flat list of employees. Employees whose manager is not
 * in the list (no manager, or a manager who is no longer employed) become roots. Every level is
 * sorted by last name, then first name.
 */
export function buildOrgTree(employees: readonly Employee[]): OrgNode[] {
  const nodes = new Map<string, OrgNode>(employees.map((employee) => [employee.id, { employee, reports: [] }]))
  const roots: OrgNode[] = []

  for (const node of nodes.values()) {
    const manager = node.employee.manager ? nodes.get(node.employee.manager.id) : undefined
    if (manager) {
      manager.reports.push(node)
    } else {
      roots.push(node)
    }
  }

  const sort = (level: OrgNode[]) => {
    level.sort(compareByName)
    level.forEach((node) => sort(node.reports))
  }
  sort(roots)

  return roots
}

/** Number of people reporting to the node, directly or indirectly. */
export function countReports(node: OrgNode): number {
  return node.reports.reduce((sum, report) => sum + 1 + countReports(report), 0)
}
