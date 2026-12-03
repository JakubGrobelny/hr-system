import { ActionIcon, Badge, Button, Card, Group, MultiSelect, Table, Text, Title, Tooltip } from '@mantine/core'
import { IconUserMinus, IconUserPlus } from '@tabler/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { employeeKeys, employeesApi, fullName, type Employee } from '../employees/api'
import { EmployeeLink } from '../organization/EmployeeTable'
import { projectQueries, projectsApi, type Project } from './api'

/** Employees assigned to the project; only they can register time in it. */
export function ProjectMembers({ project }: { project: Project }) {
  const editable = project.canManage && project.status !== 'Archived'
  const [selected, setSelected] = useState<string[]>([])
  const [removing, setRemoving] = useState<Employee | null>(null)

  // Current employees who are not members yet can be added.
  const employees = useQuery({
    queryKey: employeeKeys.search({}),
    queryFn: () => employeesApi.search({}),
    enabled: editable,
  })
  const memberIds = new Set(project.members.map((member) => member.id))
  const candidates = (employees.data ?? [])
    .filter((employee) => !memberIds.has(employee.id))
    .map((employee) => ({
      value: employee.id,
      label: employee.position ? `${fullName(employee)} (${employee.position.name})` : fullName(employee),
    }))

  const add = useNotifyingMutation({
    mutationFn: (employeeIds: string[]) => projectsApi.addMembers(project.id, employeeIds),
    invalidates: projectQueries,
    successMessage: 'Dodano pracowników do projektu.',
    onSuccess: () => setSelected([]),
    notifyOnError: true,
  })

  const remove = useNotifyingMutation({
    mutationFn: (employee: Employee) => projectsApi.removeMember(project.id, employee.id),
    invalidates: projectQueries,
    successMessage: 'Usunięto pracownika z projektu.',
    onSuccess: () => setRemoving(null),
    notifyOnError: true,
  })

  return (
    <Card withBorder radius="md" p={0}>
      <Group gap="xs" p="md">
        <Title order={4}>Członkowie projektu</Title>
        <Badge variant="light">{project.members.length}</Badge>
      </Group>

      {editable && (
        <Group align="flex-end" px="md" pb="md">
          <MultiSelect
            label="Dodaj pracowników"
            placeholder={selected.length ? undefined : 'Wybierz pracowników'}
            data={candidates}
            value={selected}
            onChange={setSelected}
            searchable
            clearable
            hidePickedOptions
            nothingFoundMessage="Brak pracowników do dodania"
            style={{ flex: 1 }}
          />
          <Button
            leftSection={<IconUserPlus size={16} />}
            disabled={selected.length === 0}
            loading={add.isPending}
            onClick={() => add.mutate(selected)}
          >
            Dodaj
          </Button>
        </Group>
      )}

      {project.members.length === 0 ? (
        <Text c="dimmed" px="md" pb="md">
          Do projektu nie przypisano jeszcze pracowników. Czas pracy w projekcie mogą rejestrować tylko jego członkowie.
        </Text>
      ) : (
        <Table.ScrollContainer minWidth={600}>
          <Table striped highlightOnHover verticalSpacing="sm">
            <Table.Thead>
              <Table.Tr>
                <Table.Th>Imię i nazwisko</Table.Th>
                <Table.Th>Stanowisko</Table.Th>
                <Table.Th>Zespół</Table.Th>
                {editable && <Table.Th />}
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {project.members.map((member) => (
                <Table.Tr key={member.id}>
                  <Table.Td>
                    <Group gap="xs" wrap="nowrap">
                      <EmployeeLink employee={{ id: member.id, name: fullName(member) }} />
                      {!member.isActive && (
                        <Badge size="xs" color="gray" variant="light">
                          Były pracownik
                        </Badge>
                      )}
                    </Group>
                  </Table.Td>
                  <Table.Td>{member.position?.name ?? <Text c="dimmed">—</Text>}</Table.Td>
                  <Table.Td>{member.team?.name ?? <Text c="dimmed">—</Text>}</Table.Td>
                  {editable && (
                    <Table.Td>
                      <Group justify="flex-end">
                        <Tooltip label="Usuń z projektu">
                          <ActionIcon
                            variant="subtle"
                            color="red"
                            aria-label={`Usuń z projektu: ${fullName(member)}`}
                            onClick={() => setRemoving(member)}
                          >
                            <IconUserMinus size={16} />
                          </ActionIcon>
                        </Tooltip>
                      </Group>
                    </Table.Td>
                  )}
                </Table.Tr>
              ))}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
      )}

      <ConfirmDialog
        opened={removing !== null}
        title="Usunąć pracownika z projektu?"
        confirmLabel="Usuń z projektu"
        loading={remove.isPending}
        onConfirm={() => removing && remove.mutate(removing)}
        onClose={() => setRemoving(null)}
      >
        Po usunięciu z projektu „{project.name}” {removing && fullName(removing)} nie zarejestruje w nim już czasu pracy.
        Dotychczasowe wpisy pozostaną.
      </ConfirmDialog>
    </Card>
  )
}
