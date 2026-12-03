import { Alert, Anchor, Button, Group, Modal, Select, Stack, TextInput, Textarea } from '@mantine/core'
import { useForm } from '@mantine/form'
import { useQuery } from '@tanstack/react-query'
import { useState, type KeyboardEvent } from 'react'
import { getErrorMessage } from '../../api/client'
import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { useAuth } from '../../auth/AuthContext'
import { Roles } from '../../auth/roles'
import { employeeKeys, employeesApi, fullName } from '../employees/api'
import { clientKeys, clientsApi, projectQueries, projectsApi, type Client, type Project } from './api'

interface ProjectFormModalProps {
  opened: boolean
  onClose: () => void
  /** Project to edit; a new project is created when omitted. */
  project?: Project
  onSaved?: (project: Project) => void
}

export function ProjectFormModal({ opened, onClose, project, onSaved }: ProjectFormModalProps) {
  return (
    <Modal opened={opened} onClose={onClose} title={project ? 'Edycja projektu' : 'Nowy projekt'} size="lg">
      {opened && <ProjectForm key={project?.id ?? 'new'} project={project} onSaved={onSaved} onDone={onClose} />}
    </Modal>
  )
}

interface FormValues {
  name: string
  description: string
  clientId: string | null
  ownerId: string | null
}

function ProjectForm({
  project,
  onSaved,
  onDone,
}: {
  project?: Project
  onSaved?: (project: Project) => void
  onDone: () => void
}) {
  const isNew = !project
  const { hasAnyRole } = useAuth()
  const [addingClient, setAddingClient] = useState(false)
  const clients = useQuery({ queryKey: clientKeys.all, queryFn: clientsApi.getAll })
  // Only an existing project has an owner to change; it can be any current employee.
  const employees = useQuery({
    queryKey: employeeKeys.search({}),
    queryFn: () => employeesApi.search({}),
    enabled: !isNew,
  })

  const form = useForm<FormValues>({
    mode: 'controlled',
    initialValues: {
      name: project?.name ?? '',
      description: project?.description ?? '',
      clientId: project?.client.id ?? null,
      ownerId: project?.owner.id ?? null,
    },
    validate: {
      name: (value) => (value.trim() ? null : 'Podaj nazwę projektu'),
      clientId: (value) => (value ? null : 'Wybierz klienta'),
      ownerId: (value) => (isNew || value ? null : 'Wybierz właściciela'),
    },
  })

  const save = useNotifyingMutation({
    mutationFn: (values: FormValues) => {
      const request = {
        name: values.name.trim(),
        description: values.description.trim() || null,
        clientId: values.clientId!,
      }
      return project
        ? projectsApi.update(project.id, { ...request, ownerId: values.ownerId! })
        : projectsApi.create(request)
    },
    invalidates: projectQueries,
    successMessage: isNew ? 'Utworzono projekt.' : 'Zapisano zmiany.',
    onSuccess: (saved) => {
      onSaved?.(saved)
      onDone()
    },
  })

  // The current owner stays selectable even if they have left, so the form does not change it silently.
  const ownerOptions = (employees.data ?? []).map((e) => ({ value: e.id, label: fullName(e) }))
  if (project && !ownerOptions.some((option) => option.value === project.owner.id)) {
    ownerOptions.unshift({ value: project.owner.id, label: project.owner.name })
  }

  const clientCreated = (client: Client) => {
    form.setFieldValue('clientId', client.id)
    setAddingClient(false)
  }

  return (
    <form onSubmit={form.onSubmit((values) => save.mutate(values))}>
      <Stack>
        {save.isError && <Alert color="red">{getErrorMessage(save.error)}</Alert>}

        <TextInput label="Nazwa" required maxLength={200} data-autofocus {...form.getInputProps('name')} />
        <Stack gap={4}>
          <Select
            label="Klient"
            placeholder="Wybierz klienta"
            required
            searchable
            data={clients.data?.map((client) => ({ value: client.id, label: client.name })) ?? []}
            nothingFoundMessage="Nie znaleziono klienta"
            {...form.getInputProps('clientId')}
          />
          {hasAnyRole(Roles.Manager) &&
            (addingClient ? (
              <NewClientInput onCreated={clientCreated} onCancel={() => setAddingClient(false)} />
            ) : (
              <Anchor component="button" type="button" size="sm" onClick={() => setAddingClient(true)}>
                Klienta nie ma na liście? Dodaj nowego
              </Anchor>
            ))}
        </Stack>
        <Textarea
          label="Opis"
          maxLength={2000}
          autosize
          minRows={3}
          maxRows={10}
          {...form.getInputProps('description')}
        />
        {!isNew && (
          <Select
            label="Właściciel"
            description="Właściciel zarządza projektem: edytuje go, zmienia jego status i przypisuje pracowników."
            required
            searchable
            data={ownerOptions}
            {...form.getInputProps('ownerId')}
          />
        )}

        <Group justify="flex-end" mt="sm">
          <Button variant="default" onClick={onDone}>
            Anuluj
          </Button>
          <Button type="submit" loading={save.isPending}>
            {isNew ? 'Utwórz projekt' : 'Zapisz'}
          </Button>
        </Group>
      </Stack>
    </form>
  )
}

/** Adds a client without leaving the project form. */
function NewClientInput({ onCreated, onCancel }: { onCreated: (client: Client) => void; onCancel: () => void }) {
  const [name, setName] = useState('')
  const create = useNotifyingMutation({
    mutationFn: (clientName: string) => clientsApi.create({ name: clientName }),
    invalidates: [clientKeys.all],
    successMessage: 'Dodano klienta.',
    onSuccess: onCreated,
    notifyOnError: true,
  })

  const submit = () => {
    if (name.trim()) create.mutate(name.trim())
  }

  // Enter adds the client instead of submitting the whole project form.
  const onKeyDown = (event: KeyboardEvent<HTMLInputElement>) => {
    if (event.key === 'Enter') {
      event.preventDefault()
      submit()
    }
  }

  return (
    <Group align="flex-end" gap="xs">
      <TextInput
        label="Nazwa nowego klienta"
        maxLength={200}
        autoFocus
        style={{ flex: 1 }}
        value={name}
        onChange={(event) => setName(event.currentTarget.value)}
        onKeyDown={onKeyDown}
      />
      <Button variant="light" onClick={submit} disabled={!name.trim()} loading={create.isPending}>
        Dodaj klienta
      </Button>
      <Button variant="subtle" color="gray" onClick={onCancel}>
        Anuluj
      </Button>
    </Group>
  )
}
