import { ActionIcon, Badge, Button, Card, Group, Switch, Table, Text, TextInput, Tooltip } from '@mantine/core'
import { IconPencil, IconSearch, IconUserPlus } from '@tabler/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { formatDate } from '../../format'
import { QueryState } from '../../pages/QueryState'
import { fullName } from '../employees/api'
import { EmployeeLink } from '../organization/EmployeeTable'
import { hrApi, hrKeys, type EmployeeRecord } from './api'
import { EmployeeFormModal } from './EmployeeFormModal'

type Editing = { mode: 'closed' } | { mode: 'new' } | { mode: 'edit'; employee: EmployeeRecord }

function matches(employee: EmployeeRecord, search: string): boolean {
  const text = `${employee.firstName} ${employee.lastName} ${employee.email}`.toLocaleLowerCase('pl')
  return search
    .toLocaleLowerCase('pl')
    .split(/\s+/)
    .filter(Boolean)
    .every((word) => text.includes(word))
}

/** All employee records (also former employees) with their employment period. */
export function EmployeesPanel() {
  const employees = useQuery({ queryKey: hrKeys.employees, queryFn: hrApi.getEmployees })
  const [search, setSearch] = useState('')
  const [showFormer, setShowFormer] = useState(false)
  const [editing, setEditing] = useState<Editing>({ mode: 'closed' })

  return (
    <>
      <Group justify="space-between" align="flex-end" mb="md">
        <Group align="flex-end">
          <TextInput
            label="Szukaj"
            placeholder="Imię, nazwisko lub e-mail"
            leftSection={<IconSearch size={16} />}
            value={search}
            onChange={(event) => setSearch(event.currentTarget.value)}
          />
          <Switch
            label="Pokaż byłych pracowników"
            checked={showFormer}
            onChange={(event) => setShowFormer(event.currentTarget.checked)}
            mb={8}
          />
        </Group>
        <Button leftSection={<IconUserPlus size={16} />} onClick={() => setEditing({ mode: 'new' })}>
          Dodaj pracownika
        </Button>
      </Group>

      <Card withBorder radius="md" p={0}>
        <QueryState query={employees}>
          {(data) => {
            const visible = data.filter((e) => (showFormer || e.isActive) && matches(e, search))
            if (visible.length === 0) {
              return (
                <Text c="dimmed" p="md">
                  Brak pracowników spełniających kryteria.
                </Text>
              )
            }
            return (
              <Table.ScrollContainer minWidth={900}>
                <Table striped highlightOnHover verticalSpacing="sm">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Imię i nazwisko</Table.Th>
                      <Table.Th>Stanowisko</Table.Th>
                      <Table.Th>Zespół</Table.Th>
                      <Table.Th>Przełożony</Table.Th>
                      <Table.Th>Zatrudniony od</Table.Th>
                      <Table.Th>Zatrudniony do</Table.Th>
                      <Table.Th>Etat</Table.Th>
                      <Table.Th />
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {visible.map((employee) => (
                      <Table.Tr key={employee.id}>
                        <Table.Td>
                          <Group gap="xs" wrap="nowrap">
                            <div>
                              <Text fw={500} size="sm">
                                {fullName(employee)}
                              </Text>
                              <Text c="dimmed" size="xs">
                                {employee.email}
                              </Text>
                            </div>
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
                        <Table.Td>{formatDate(employee.hireDate)}</Table.Td>
                        <Table.Td>{formatDate(employee.employmentEndDate)}</Table.Td>
                        <Table.Td>
                          {employee.workingTimeNumerator === employee.workingTimeDenominator
                            ? 'pełny'
                            : `${employee.workingTimeNumerator}/${employee.workingTimeDenominator}`}
                        </Table.Td>
                        <Table.Td>
                          <Tooltip label="Edytuj">
                            <ActionIcon
                              variant="subtle"
                              aria-label={`Edytuj: ${fullName(employee)}`}
                              onClick={() => setEditing({ mode: 'edit', employee })}
                            >
                              <IconPencil size={16} />
                            </ActionIcon>
                          </Tooltip>
                        </Table.Td>
                      </Table.Tr>
                    ))}
                  </Table.Tbody>
                </Table>
              </Table.ScrollContainer>
            )
          }}
        </QueryState>
      </Card>

      <EmployeeFormModal
        opened={editing.mode !== 'closed'}
        onClose={() => setEditing({ mode: 'closed' })}
        employee={editing.mode === 'edit' ? editing.employee : undefined}
        employees={employees.data ?? []}
      />
    </>
  )
}
