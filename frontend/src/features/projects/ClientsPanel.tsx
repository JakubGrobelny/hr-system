import { ActionIcon, Alert, Anchor, Button, Card, Group, Modal, Stack, Table, Text, TextInput, Tooltip } from '@mantine/core'
import { useForm } from '@mantine/form'
import { IconPencil, IconPlus, IconTrash } from '@tabler/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { getErrorMessage } from '../../api/client'
import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { QueryState } from '../../pages/QueryState'
import { clientKeys, clientsApi, projectQueries, type Client } from './api'

type Editing = { mode: 'closed' } | { mode: 'new' } | { mode: 'edit'; client: Client }

/** Clients, maintained by managers. */
export function ClientsPanel() {
  const clients = useQuery({ queryKey: clientKeys.all, queryFn: clientsApi.getAll })
  const [editing, setEditing] = useState<Editing>({ mode: 'closed' })
  const [deleting, setDeleting] = useState<Client | null>(null)

  const remove = useNotifyingMutation({
    mutationFn: (client: Client) => clientsApi.delete(client.id),
    invalidates: projectQueries,
    successMessage: 'Usunięto klienta.',
    onSuccess: () => setDeleting(null),
    notifyOnError: true,
  })

  const closeEditor = () => setEditing({ mode: 'closed' })

  return (
    <>
      <Group justify="flex-end" mb="md">
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing({ mode: 'new' })}>
          Dodaj klienta
        </Button>
      </Group>

      <Card withBorder radius="md" p={0}>
        <QueryState query={clients}>
          {(data) =>
            data.length === 0 ? (
              <Text c="dimmed" p="md">
                Nie dodano jeszcze klientów.
              </Text>
            ) : (
              <Table striped highlightOnHover verticalSpacing="sm">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Nazwa</Table.Th>
                    <Table.Th>Projekty</Table.Th>
                    <Table.Th />
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {data.map((client) => (
                    <Table.Tr key={client.id}>
                      <Table.Td fw={500}>{client.name}</Table.Td>
                      <Table.Td>
                        {client.projectCount > 0 ? (
                          <Anchor component={Link} to={`/projects?clientId=${client.id}`}>
                            {client.projectCount}
                          </Anchor>
                        ) : (
                          0
                        )}
                      </Table.Td>
                      <Table.Td>
                        <Group gap={4} justify="flex-end" wrap="nowrap">
                          <Tooltip label="Edytuj">
                            <ActionIcon
                              variant="subtle"
                              aria-label={`Edytuj: ${client.name}`}
                              onClick={() => setEditing({ mode: 'edit', client })}
                            >
                              <IconPencil size={16} />
                            </ActionIcon>
                          </Tooltip>
                          <Tooltip label="Usuń">
                            <ActionIcon
                              variant="subtle"
                              color="red"
                              aria-label={`Usuń: ${client.name}`}
                              onClick={() => setDeleting(client)}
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
        title={editing.mode === 'edit' ? 'Edycja klienta' : 'Nowy klient'}
      >
        {editing.mode !== 'closed' && (
          <ClientForm
            key={editing.mode === 'edit' ? editing.client.id : 'new'}
            client={editing.mode === 'edit' ? editing.client : undefined}
            onDone={closeEditor}
          />
        )}
      </Modal>

      <ConfirmDialog
        opened={deleting !== null}
        title="Usunąć klienta?"
        loading={remove.isPending}
        onConfirm={() => deleting && remove.mutate(deleting)}
        onClose={() => setDeleting(null)}
      >
        Klient „{deleting?.name}” zostanie usunięty. Można usunąć tylko klienta, który nie ma żadnych projektów (również
        zarchiwizowanych).
      </ConfirmDialog>
    </>
  )
}

function ClientForm({ client, onDone }: { client?: Client; onDone: () => void }) {
  const form = useForm({
    mode: 'controlled',
    initialValues: { name: client?.name ?? '' },
    validate: { name: (value) => (value.trim() ? null : 'Podaj nazwę klienta') },
  })

  const save = useNotifyingMutation({
    mutationFn: (values: { name: string }) => {
      const request = { name: values.name.trim() }
      return client ? clientsApi.update(client.id, request) : clientsApi.create(request)
    },
    invalidates: projectQueries,
    successMessage: client ? 'Zapisano klienta.' : 'Dodano klienta.',
    onSuccess: onDone,
  })

  return (
    <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
      <Stack>
        {save.isError && <Alert color="red">{getErrorMessage(save.error)}</Alert>}
        <TextInput label="Nazwa" required maxLength={200} data-autofocus {...form.getInputProps('name')} />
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
