import { ActionIcon, Alert, Button, Card, Group, Modal, Stack, Table, Text, TextInput, Textarea, Tooltip } from '@mantine/core'
import { useForm } from '@mantine/form'
import { IconPencil, IconPlus, IconTrash } from '@tabler/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { getErrorMessage } from '../../api/client'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { QueryState } from '../../pages/QueryState'
import { organizationApi, organizationKeys, type Team } from '../organization/api'
import { useHrMutation } from './useHrMutation'

type Editing = { mode: 'closed' } | { mode: 'new' } | { mode: 'edit'; team: Team }

export function TeamsPanel() {
  const teams = useQuery({ queryKey: organizationKeys.teams, queryFn: organizationApi.getTeams })
  const [editing, setEditing] = useState<Editing>({ mode: 'closed' })
  const [deleting, setDeleting] = useState<Team | null>(null)

  const remove = useHrMutation({
    mutationFn: (team: Team) => organizationApi.deleteTeam(team.id),
    successMessage: 'Usunięto zespół.',
    onSuccess: () => setDeleting(null),
    notifyOnError: true,
  })

  const closeEditor = () => setEditing({ mode: 'closed' })

  return (
    <>
      <Group justify="flex-end" mb="md">
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing({ mode: 'new' })}>
          Dodaj zespół
        </Button>
      </Group>

      <Card withBorder radius="md" p={0}>
        <QueryState query={teams}>
          {(data) =>
            data.length === 0 ? (
              <Text c="dimmed" p="md">
                Nie zdefiniowano jeszcze zespołów.
              </Text>
            ) : (
              <Table striped highlightOnHover verticalSpacing="sm">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Nazwa</Table.Th>
                    <Table.Th>Opis</Table.Th>
                    <Table.Th>Pracownicy</Table.Th>
                    <Table.Th />
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {data.map((team) => (
                    <Table.Tr key={team.id}>
                      <Table.Td fw={500}>{team.name}</Table.Td>
                      <Table.Td>{team.description ?? <Text c="dimmed">—</Text>}</Table.Td>
                      <Table.Td>{team.memberCount}</Table.Td>
                      <Table.Td>
                        <Group gap={4} justify="flex-end" wrap="nowrap">
                          <Tooltip label="Edytuj">
                            <ActionIcon
                              variant="subtle"
                              aria-label={`Edytuj: ${team.name}`}
                              onClick={() => setEditing({ mode: 'edit', team })}
                            >
                              <IconPencil size={16} />
                            </ActionIcon>
                          </Tooltip>
                          <Tooltip label="Usuń">
                            <ActionIcon
                              variant="subtle"
                              color="red"
                              aria-label={`Usuń: ${team.name}`}
                              onClick={() => setDeleting(team)}
                            >
                              <IconTrash size={16} />
                            </ActionIcon>
                          </Tooltip>
                        </Group>
                      </Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            )
          }
        </QueryState>
      </Card>

      <Modal
        opened={editing.mode !== 'closed'}
        onClose={closeEditor}
        title={editing.mode === 'edit' ? 'Edycja zespołu' : 'Nowy zespół'}
      >
        {editing.mode !== 'closed' && (
          <TeamForm
            key={editing.mode === 'edit' ? editing.team.id : 'new'}
            team={editing.mode === 'edit' ? editing.team : undefined}
            onDone={closeEditor}
          />
        )}
      </Modal>

      <ConfirmDialog
        opened={deleting !== null}
        title="Usunąć zespół?"
        loading={remove.isPending}
        onConfirm={() => deleting && remove.mutate(deleting)}
        onClose={() => setDeleting(null)}
      >
        Zespół „{deleting?.name}” zostanie usunięty. Można usunąć tylko zespół, do którego nie jest przypisany żaden
        pracownik (również były).
      </ConfirmDialog>
    </>
  )
}

function TeamForm({ team, onDone }: { team?: Team; onDone: () => void }) {
  const form = useForm({
    mode: 'controlled',
    initialValues: { name: team?.name ?? '', description: team?.description ?? '' },
    validate: { name: (value) => (value.trim() ? null : 'Podaj nazwę zespołu') },
  })

  const save = useHrMutation({
    mutationFn: (values: { name: string; description: string }) => {
      const request = { name: values.name.trim(), description: values.description.trim() || null }
      return team ? organizationApi.updateTeam(team.id, request) : organizationApi.createTeam(request)
    },
    successMessage: team ? 'Zapisano zespół.' : 'Dodano zespół.',
    onSuccess: onDone,
  })

  return (
    <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
      <Stack>
        {save.isError && <Alert color="red">{getErrorMessage(save.error)}</Alert>}
        <TextInput label="Nazwa" required maxLength={100} data-autofocus {...form.getInputProps('name')} />
        <Textarea label="Opis" maxLength={500} autosize minRows={2} {...form.getInputProps('description')} />
        <Group justify="flex-end">
          <Button variant="default" onClick={onDone}>
            Anuluj
          </Button>
          <Button type="submit" loading={save.isPending}>
            Zapisz
          </Button>
        </Group>
      </Stack>
    </form>
  )
}
