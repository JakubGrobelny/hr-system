import { Anchor, Badge, Button, Card, Group, SegmentedControl, Select, Switch, Table, Text, TextInput } from '@mantine/core'
import { IconPlus, IconSearch } from '@tabler/icons-react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { useAuth } from '../../auth/AuthContext'
import { Roles } from '../../auth/roles'
import { QueryState } from '../../pages/QueryState'
import { EmployeeLink } from '../organization/EmployeeTable'
import { clientKeys, clientsApi, projectKeys, projectsApi, type ProjectSearch, type ProjectSummary } from './api'
import { ProjectFormModal } from './ProjectFormModal'
import { projectPath } from './paths'
import { isProjectStatus, projectStatusFilterLabels, projectStatuses } from './projectStatus'

function matches(project: ProjectSummary, search: string): boolean {
  const text = `${project.name} ${project.client.name}`.toLocaleLowerCase('pl')
  return search
    .toLocaleLowerCase('pl')
    .split(/\s+/)
    .filter(Boolean)
    .every((word) => text.includes(word))
}

/** Projects by status. Filters live in the URL, so returning from a project keeps them. */
export function ProjectList() {
  const { hasAnyRole } = useAuth()
  const navigate = useNavigate()
  const [params, setParams] = useSearchParams()
  const [search, setSearch] = useState('')
  const [creating, setCreating] = useState(false)

  const statusParam = params.get('status')
  const filters: ProjectSearch = {
    status: isProjectStatus(statusParam) ? statusParam : 'Active',
    clientId: params.get('clientId'),
    mine: params.get('mine') === 'true',
  }

  const projects = useQuery({
    queryKey: projectKeys.list(filters),
    queryFn: () => projectsApi.search(filters),
    placeholderData: keepPreviousData,
  })
  const clients = useQuery({ queryKey: clientKeys.all, queryFn: clientsApi.getAll })

  const setParam = (name: string, value: string | null) =>
    setParams(
      (current) => {
        const next = new URLSearchParams(current)
        if (value) next.set(name, value)
        else next.delete(name)
        return next
      },
      { replace: true },
    )

  return (
    <>
      <Group justify="space-between" align="flex-end" mb="md">
        <SegmentedControl
          data={projectStatuses.map((status) => ({ value: status, label: projectStatusFilterLabels[status] }))}
          value={filters.status!}
          onChange={(value) => setParam('status', value === 'Active' ? null : value)}
        />
        {hasAnyRole(Roles.Manager) && (
          <Button leftSection={<IconPlus size={16} />} onClick={() => setCreating(true)}>
            Nowy projekt
          </Button>
        )}
      </Group>

      <Group align="flex-end" mb="md">
        <TextInput
          label="Szukaj"
          placeholder="Nazwa projektu lub klienta"
          leftSection={<IconSearch size={16} />}
          value={search}
          onChange={(event) => setSearch(event.currentTarget.value)}
        />
        <Select
          label="Klient"
          placeholder="Wszyscy klienci"
          data={clients.data?.map((client) => ({ value: client.id, label: client.name })) ?? []}
          value={filters.clientId ?? null}
          onChange={(value) => setParam('clientId', value)}
          searchable
          clearable
        />
        <Switch
          label="Tylko moje projekty"
          checked={filters.mine}
          onChange={(event) => setParam('mine', event.currentTarget.checked ? 'true' : null)}
          mb={8}
        />
      </Group>

      <Card withBorder radius="md" p={0}>
        <QueryState query={projects}>
          {(data) => {
            const visible = data.filter((project) => matches(project, search))
            if (visible.length === 0) {
              return (
                <Text c="dimmed" p="md">
                  Brak projektów spełniających kryteria.
                </Text>
              )
            }
            return (
              <Table.ScrollContainer minWidth={700}>
                <Table striped highlightOnHover verticalSpacing="sm">
                  <Table.Thead>
                    <Table.Tr>
                      <Table.Th>Projekt</Table.Th>
                      <Table.Th>Klient</Table.Th>
                      <Table.Th>Właściciel</Table.Th>
                      <Table.Th>Członkowie</Table.Th>
                    </Table.Tr>
                  </Table.Thead>
                  <Table.Tbody>
                    {visible.map((project) => (
                      <Table.Tr key={project.id}>
                        <Table.Td>
                          <Group gap="xs" wrap="nowrap">
                            <Anchor component={Link} to={projectPath(project.id)} fw={500}>
                              {project.name}
                            </Anchor>
                            {project.isMember && (
                              <Badge size="xs" variant="light">
                                Członek
                              </Badge>
                            )}
                            {project.canManage && (
                              <Badge size="xs" variant="light" color="violet">
                                Zarządzasz
                              </Badge>
                            )}
                          </Group>
                        </Table.Td>
                        <Table.Td>{project.client.name}</Table.Td>
                        <Table.Td>
                          <EmployeeLink employee={project.owner} />
                        </Table.Td>
                        <Table.Td>{project.memberCount}</Table.Td>
                      </Table.Tr>
                    ))}
                  </Table.Tbody>
                </Table>
              </Table.ScrollContainer>
            )
          }}
        </QueryState>
      </Card>

      <ProjectFormModal
        opened={creating}
        onClose={() => setCreating(false)}
        onSaved={(project) => navigate(projectPath(project.id))}
      />
    </>
  )
}
