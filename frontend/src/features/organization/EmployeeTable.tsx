import { Anchor, Badge, Group, Table, Text } from '@mantine/core'
import { Link } from 'react-router'
import { fullName, type EntityRef, type Employee } from '../employees/api'
import { profilePath } from './paths'

export function EmployeeLink({ employee }: { employee: EntityRef | null }) {
  if (!employee) return <Text c="dimmed">—</Text>
  return (
    <Anchor component={Link} to={profilePath(employee.id)}>
      {employee.name}
    </Anchor>
  )
}

/** Directory table with the public profile data: name, position, team and manager. */
export function EmployeeTable({ employees }: { employees: Employee[] }) {
  return (
    <Table.ScrollContainer minWidth={700}>
      <Table striped highlightOnHover verticalSpacing="sm">
        <Table.Thead>
          <Table.Tr>
            <Table.Th>Imię i nazwisko</Table.Th>
            <Table.Th>Stanowisko</Table.Th>
            <Table.Th>Zespół</Table.Th>
            <Table.Th>Przełożony</Table.Th>
            <Table.Th>E-mail</Table.Th>
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {employees.map((employee) => (
            <Table.Tr key={employee.id}>
              <Table.Td>
                <Group gap="xs" wrap="nowrap">
                  <EmployeeLink employee={{ id: employee.id, name: fullName(employee) }} />
                  {!employee.isActive && (
                    <Badge size="xs" color="gray" variant="light">
                      Były pracownik
                    </Badge>
                  )}
                </Group>
              </Table.Td>
              <Table.Td>{employee.position?.name ?? <Text c="dimmed">—</Text>}</Table.Td>
              <Table.Td>{employee.team?.name ?? <Text c="dimmed">—</Text>}</Table.Td>
              <Table.Td>
                <EmployeeLink employee={employee.manager} />
              </Table.Td>
              <Table.Td>
                <Anchor href={`mailto:${employee.email}`} size="sm">
                  {employee.email}
                </Anchor>
              </Table.Td>
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
    </Table.ScrollContainer>
  )
}
