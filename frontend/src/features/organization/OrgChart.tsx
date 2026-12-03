import { Anchor, Avatar, Badge, Card, Group, Text, Tree, getTreeExpandedState, useTree, type TreeNodeData } from '@mantine/core'
import { IconChevronRight } from '@tabler/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useMemo } from 'react'
import { Link } from 'react-router'
import { QueryState } from '../../pages/QueryState'
import { employeeKeys, employeesApi, fullName, type Employee } from '../employees/api'
import { profilePath } from './paths'
import { buildOrgTree, countReports, type OrgNode } from './orgTree'

/** Reporting hierarchy of all current employees, built from their direct managers. */
export function OrgChart() {
  const employees = useQuery({ queryKey: employeeKeys.search({}), queryFn: () => employeesApi.search({}) })

  return (
    <Card withBorder radius="md">
      <QueryState query={employees}>{(data) => <OrgTree employees={data} />}</QueryState>
    </Card>
  )
}

function toTreeNode(node: OrgNode): TreeNodeData {
  return { value: node.employee.id, label: fullName(node.employee), children: node.reports.map(toTreeNode) }
}

function OrgTree({ employees }: { employees: Employee[] }) {
  const { data, nodesById } = useMemo(() => {
    const roots = buildOrgTree(employees)
    const byId = new Map<string, OrgNode>()
    const index = (node: OrgNode) => {
      byId.set(node.employee.id, node)
      node.reports.forEach(index)
    }
    roots.forEach(index)
    return { data: roots.map(toTreeNode), nodesById: byId }
  }, [employees])

  const tree = useTree({ initialExpandedState: getTreeExpandedState(data, '*') })

  if (data.length === 0) {
    return <Text c="dimmed">Brak pracowników.</Text>
  }

  return (
    <Tree
      data={data}
      tree={tree}
      levelOffset="xl"
      withLines
      aria-label="Schemat organizacyjny"
      renderNode={({ node, expanded, hasChildren, elementProps }) => {
        const orgNode = nodesById.get(node.value)
        if (!orgNode) return null
        const { employee } = orgNode
        const reports = countReports(orgNode)

        return (
          <Group gap="xs" wrap="nowrap" py={4} {...elementProps}>
            <IconChevronRight
              size={14}
              style={{
                visibility: hasChildren ? 'visible' : 'hidden',
                transform: expanded ? 'rotate(90deg)' : undefined,
                transition: 'transform 150ms ease',
              }}
            />
            <Avatar size="sm" radius="xl" color="blue">
              {employee.firstName[0]}
              {employee.lastName[0]}
            </Avatar>
            <div>
              <Anchor
                component={Link}
                to={profilePath(employee.id)}
                size="sm"
                fw={500}
                onClick={(event) => event.stopPropagation()}
              >
                {fullName(employee)}
              </Anchor>
              <Text size="xs" c="dimmed">
                {[employee.position?.name, employee.team?.name].filter(Boolean).join(' · ') || 'Brak stanowiska'}
              </Text>
            </div>
            {reports > 0 && (
              <Badge size="xs" variant="light" title="Liczba podwładnych (bezpośrednich i pośrednich)">
                {reports}
              </Badge>
            )}
          </Group>
        )
      }}
    />
  )
}
