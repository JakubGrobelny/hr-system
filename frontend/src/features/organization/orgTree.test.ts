import { describe, expect, it } from 'vitest'
import type { Employee } from '../employees/api'
import { buildOrgTree, countReports } from './orgTree'

function employee(id: string, lastName: string, managerId: string | null = null): Employee {
  return {
    id,
    firstName: 'Jan',
    lastName,
    email: `${id}@hr.local`,
    isActive: true,
    team: null,
    position: null,
    manager: managerId ? { id: managerId, name: 'Manager' } : null,
  }
}

describe('buildOrgTree', () => {
  it('nests employees under their managers', () => {
    const tree = buildOrgTree([
      employee('ceo', 'Prezes'),
      employee('cto', 'Techniczny', 'ceo'),
      employee('dev', 'Programista', 'cto'),
    ])

    expect(tree).toHaveLength(1)
    expect(tree[0].employee.id).toBe('ceo')
    expect(tree[0].reports[0].employee.id).toBe('cto')
    expect(tree[0].reports[0].reports[0].employee.id).toBe('dev')
    expect(countReports(tree[0])).toBe(2)
  })

  it('treats employees whose manager is missing from the list as roots', () => {
    const tree = buildOrgTree([employee('a', 'Adamski', 'former-manager'), employee('b', 'Bąk')])

    expect(tree.map((node) => node.employee.id)).toEqual(['a', 'b'])
  })

  it('sorts every level by last name using Polish collation', () => {
    const tree = buildOrgTree([
      employee('boss', 'Szef'),
      employee('z', 'Żak', 'boss'),
      employee('l', 'Łuczak', 'boss'),
      employee('m', 'Lis', 'boss'),
    ])

    expect(tree[0].reports.map((node) => node.employee.lastName)).toEqual(['Lis', 'Łuczak', 'Żak'])
  })
})
