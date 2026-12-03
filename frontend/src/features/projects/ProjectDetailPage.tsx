import { Alert, Badge, Button, Card, Group, SimpleGrid, Stack, Text, Title } from '@mantine/core'
import { IconArrowLeft, IconPencil } from '@tabler/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { Field } from '../../components/Field'
import { formatTimestampDate } from '../../format'
import { QueryState } from '../../pages/QueryState'
import { EmployeeLink } from '../organization/EmployeeTable'
import { projectKeys, projectQueries, projectsApi, type Project, type ProjectStatus } from './api'
import { ProjectFormModal } from './ProjectFormModal'
import { ProjectMembers } from './ProjectMembers'
import { projectStatusColors, projectStatusLabels, statusActions, type StatusAction } from './projectStatus'

export function ProjectDetailPage() {
  const { id = '' } = useParams()
  const project = useQuery({ queryKey: projectKeys.detail(id), queryFn: () => projectsApi.getById(id) })

  return (
    <Stack>
      <Group>
        <Button component={Link} to="/projects" variant="subtle" leftSection={<IconArrowLeft size={16} />} px={0}>
          Projekty
        </Button>
      </Group>
      <QueryState query={project}>{(data) => <ProjectDetails project={data} />}</QueryState>
    </Stack>
  )
}

const statusNotes: Partial<Record<ProjectStatus, string>> = {
  Closed: 'Projekt jest zamknięty: nie można rejestrować w nim nowych wpisów czasu pracy.',
  Archived: 'Projekt jest zarchiwizowany i dostępny tylko do odczytu.',
}

function ProjectDetails({ project }: { project: Project }) {
  const [editing, setEditing] = useState(false)
  const [pendingAction, setPendingAction] = useState<StatusAction | null>(null)

  const changeStatus = useNotifyingMutation({
    mutationFn: (target: ProjectStatus) => projectsApi.changeStatus(project.id, target),
    invalidates: projectQueries,
    successMessage: 'Zmieniono status projektu.',
    onSuccess: () => setPendingAction(null),
    notifyOnError: true,
  })

  const statusNote = statusNotes[project.status]

  return (
    <>
      <Card withBorder radius="md">
        <Group justify="space-between" align="flex-start" mb="md">
          <div>
            <Group gap="xs">
              <Title order={2}>{project.name}</Title>
              <Badge color={projectStatusColors[project.status]} variant="light">
                {projectStatusLabels[project.status]}
              </Badge>
            </Group>
            <Text c="dimmed">{project.client.name}</Text>
          </div>
          {project.canManage && (
            <Group gap="xs">
              {project.status !== 'Archived' && (
                <Button variant="default" leftSection={<IconPencil size={16} />} onClick={() => setEditing(true)}>
                  Edytuj
                </Button>
              )}
              {statusActions(project.status).map((action) => (
                <Button key={action.target} variant="light" color={action.color} onClick={() => setPendingAction(action)}>
                  {action.label}
                </Button>
              ))}
            </Group>
          )}
        </Group>

        {statusNote && (
          <Alert color="gray" mb="md">
            {statusNote}
          </Alert>
        )}

        <Text mb="lg" style={{ whiteSpace: 'pre-wrap' }} c={project.description ? undefined : 'dimmed'}>
          {project.description ?? 'Brak opisu.'}
        </Text>

        <SimpleGrid cols={{ base: 1, sm: 2, md: 4 }}>
          <Field label="Właściciel">
            <EmployeeLink employee={project.owner} />
          </Field>
          <Field label="Utworzony">
            <Text>{formatTimestampDate(project.createdAt)}</Text>
          </Field>
          {project.closedAt && (
            <Field label="Zakończony">
              <Text>{formatTimestampDate(project.closedAt)}</Text>
            </Field>
          )}
          {project.archivedAt && (
            <Field label="Zarchiwizowany">
              <Text>{formatTimestampDate(project.archivedAt)}</Text>
            </Field>
          )}
        </SimpleGrid>
      </Card>

      <ProjectMembers project={project} />

      <ProjectFormModal opened={editing} onClose={() => setEditing(false)} project={project} />

      <ConfirmDialog
        opened={pendingAction !== null}
        title={`${pendingAction?.label ?? ''}?`}
        confirmLabel={pendingAction?.label}
        confirmColor={pendingAction?.color}
        loading={changeStatus.isPending}
        onConfirm={() => pendingAction && changeStatus.mutate(pendingAction.target)}
        onClose={() => setPendingAction(null)}
      >
        {pendingAction?.description}
      </ConfirmDialog>
    </>
  )
}
