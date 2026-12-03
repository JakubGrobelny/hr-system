import { ActionIcon, Alert, Button, Card, Group, Modal, Stack, Table, Text, TextInput, Tooltip } from '@mantine/core'
import { useForm } from '@mantine/form'
import { IconPencil, IconPlus, IconTrash } from '@tabler/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { getErrorMessage } from '../../api/client'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { QueryState } from '../../pages/QueryState'
import { organizationApi, organizationKeys, type Position } from '../organization/api'
import { useHrMutation } from './useHrMutation'

type Editing = { mode: 'closed' } | { mode: 'new' } | { mode: 'edit'; position: Position }

export function PositionsPanel() {
  const positions = useQuery({ queryKey: organizationKeys.positions, queryFn: organizationApi.getPositions })
  const [editing, setEditing] = useState<Editing>({ mode: 'closed' })
  const [deleting, setDeleting] = useState<Position | null>(null)

  const remove = useHrMutation({
    mutationFn: (position: Position) => organizationApi.deletePosition(position.id),
    successMessage: 'Usunięto stanowisko.',
    onSuccess: () => setDeleting(null),
    notifyOnError: true,
  })

  const closeEditor = () => setEditing({ mode: 'closed' })

  return (
    <>
      <Group justify="flex-end" mb="md">
        <Button leftSection={<IconPlus size={16} />} onClick={() => setEditing({ mode: 'new' })}>
          Dodaj stanowisko
        </Button>
      </Group>

      <Card withBorder radius="md" p={0}>
        <QueryState query={positions}>
          {(data) =>
            data.length === 0 ? (
              <Text c="dimmed" p="md">
                Nie zdefiniowano jeszcze stanowisk.
              </Text>
            ) : (
              <Table striped highlightOnHover verticalSpacing="sm">
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Nazwa</Table.Th>
                    <Table.Th>Pracownicy</Table.Th>
                    <Table.Th />
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {data.map((position) => (
                    <Table.Tr key={position.id}>
                      <Table.Td fw={500}>{position.name}</Table.Td>
                      <Table.Td>{position.employeeCount}</Table.Td>
                      <Table.Td>
                        <Group gap={4} justify="flex-end" wrap="nowrap">
                          <Tooltip label="Edytuj">
                            <ActionIcon
                              variant="subtle"
                              aria-label={`Edytuj: ${position.name}`}
                              onClick={() => setEditing({ mode: 'edit', position })}
                            >
                              <IconPencil size={16} />
                            </ActionIcon>
                          </Tooltip>
                          <Tooltip label="Usuń">
                            <ActionIcon
                              variant="subtle"
                              color="red"
                              aria-label={`Usuń: ${position.name}`}
                              onClick={() => setDeleting(position)}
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
        title={editing.mode === 'edit' ? 'Edycja stanowiska' : 'Nowe stanowisko'}
      >
        {editing.mode !== 'closed' && (
          <PositionForm
            key={editing.mode === 'edit' ? editing.position.id : 'new'}
            position={editing.mode === 'edit' ? editing.position : undefined}
            onDone={closeEditor}
          />
        )}
      </Modal>

      <ConfirmDialog
        opened={deleting !== null}
        title="Usunąć stanowisko?"
        loading={remove.isPending}
        onConfirm={() => deleting && remove.mutate(deleting)}
        onClose={() => setDeleting(null)}
      >
        Stanowisko „{deleting?.name}” zostanie usunięte. Można usunąć tylko stanowisko, którego nie zajmuje żaden
        pracownik (również były).
      </ConfirmDialog>
    </>
  )
}

function PositionForm({ position, onDone }: { position?: Position; onDone: () => void }) {
  const form = useForm({
    mode: 'controlled',
    initialValues: { name: position?.name ?? '' },
    validate: { name: (value) => (value.trim() ? null : 'Podaj nazwę stanowiska') },
  })

  const save = useHrMutation({
    mutationFn: (values: { name: string }) => {
      const request = { name: values.name.trim() }
      return position ? organizationApi.updatePosition(position.id, request) : organizationApi.createPosition(request)
    },
    successMessage: position ? 'Zapisano stanowisko.' : 'Dodano stanowisko.',
    onSuccess: onDone,
  })

  return (
    <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
      <Stack>
        {save.isError && <Alert color="red">{getErrorMessage(save.error)}</Alert>}
        <TextInput label="Nazwa" required maxLength={100} data-autofocus {...form.getInputProps('name')} />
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
