import { Alert, Button, Card, Group, Select, TextInput } from '@mantine/core'
import { IconDeviceFloppy, IconPlayerPlayFilled, IconPlayerStopFilled } from '@tabler/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { QueryState } from '../../pages/QueryState'
import { timeTrackingApi, timeTrackingKeys, type TimeEntry, type TimeTrackingProject, type TimerRequest } from './api'
import { Elapsed } from './Elapsed'
import { projectOptions } from './projectOptions'

/** Starts and stops the timer; while it runs, its project and description can be changed. */
export function TimerBar() {
  const timer = useQuery({ queryKey: timeTrackingKeys.timer, queryFn: timeTrackingApi.getTimer })
  const projects = useQuery({ queryKey: timeTrackingKeys.projects, queryFn: timeTrackingApi.getProjects })

  return (
    <Card withBorder radius="md">
      <QueryState query={timer}>
        {(running) => (
          // A new timer (or none) resets the inputs to its values.
          <TimerForm key={running?.id ?? 'idle'} running={running} projects={projects.data ?? []} />
        )}
      </QueryState>
      {projects.data?.length === 0 && !timer.data && (
        <Alert color="gray" mt="md">
          Nie ma aktywnych projektów, w których możesz rejestrować czas pracy. Właściciel projektu może dodać Cię do
          jego członków.
        </Alert>
      )}
    </Card>
  )
}

function TimerForm({ running, projects }: { running: TimeEntry | null; projects: TimeTrackingProject[] }) {
  const [projectId, setProjectId] = useState<string | null>(running?.project.id ?? null)
  const [description, setDescription] = useState(running?.description ?? '')

  const invalidates = [timeTrackingKeys.all]
  const start = useNotifyingMutation({
    mutationFn: timeTrackingApi.startTimer,
    invalidates,
    successMessage: 'Uruchomiono timer.',
    notifyOnError: true,
  })
  const update = useNotifyingMutation({
    mutationFn: timeTrackingApi.updateTimer,
    invalidates,
    successMessage: 'Zapisano zmiany.',
    notifyOnError: true,
  })
  const stop = useNotifyingMutation<void, TimeEntry[]>({
    mutationFn: () => timeTrackingApi.stopTimer(),
    invalidates,
    successMessage: 'Zatrzymano timer.',
    notifyOnError: true,
  })

  const request: TimerRequest | null =
    projectId && description.trim() ? { projectId, description: description.trim() } : null
  const changed = running !== null && (projectId !== running.project.id || description.trim() !== running.description)

  const submit = (event: FormEvent) => {
    event.preventDefault()
    if (!request) return
    if (!running) start.mutate(request)
    else if (changed) update.mutate(request)
  }

  return (
    <form onSubmit={submit}>
      <Group align="flex-end">
        <Select
          label="Projekt"
          placeholder="Wybierz projekt"
          data={projectOptions(projects, running ?? undefined)}
          value={projectId}
          onChange={setProjectId}
          searchable
          nothingFoundMessage="Nie znaleziono projektu"
          style={{ flex: '1 1 220px' }}
        />
        <TextInput
          label="Opis"
          placeholder="Nad czym pracujesz?"
          maxLength={500}
          value={description}
          onChange={(event) => setDescription(event.currentTarget.value)}
          style={{ flex: '2 1 300px' }}
        />
        {running ? (
          <Group gap="sm" wrap="nowrap">
            <Elapsed startedAt={running.startedAt} fw={600} size="xl" miw={90} ta="right" />
            {changed && (
              <Button
                type="submit"
                variant="default"
                leftSection={<IconDeviceFloppy size={16} />}
                disabled={!request}
                loading={update.isPending}
              >
                Zapisz
              </Button>
            )}
            <Button
              color="red"
              leftSection={<IconPlayerStopFilled size={16} />}
              loading={stop.isPending}
              onClick={() => stop.mutate()}
            >
              Zatrzymaj
            </Button>
          </Group>
        ) : (
          <Button
            type="submit"
            color="green"
            leftSection={<IconPlayerPlayFilled size={16} />}
            disabled={!request}
            loading={start.isPending}
          >
            Start
          </Button>
        )}
      </Group>
    </form>
  )
}
