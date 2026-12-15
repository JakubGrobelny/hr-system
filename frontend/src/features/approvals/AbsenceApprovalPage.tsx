import { Alert, Badge, Button, Card, Group, SimpleGrid, Stack, Text, Title } from '@mantine/core'
import { IconArrowLeft, IconCheck, IconX } from '@tabler/icons-react'
import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { Field } from '../../components/Field'
import { formatDateRange, formatTimestamp } from '../../format'
import { QueryState } from '../../pages/QueryState'
import { TeamAbsencesCard } from '../absenceCalendar/TeamAbsencesCard'
import {
  absenceStatusColors,
  absenceStatusLabels,
  absenceTypeLabels,
  formatHours,
  formatLeave,
  usesAnnualLeave,
} from '../absences/absenceTypes'
import { absenceKeys, absencesApi, type AbsenceRequest } from '../absences/api'
import { EmployeeLink } from '../organization/EmployeeTable'
import { approvalKeys } from './api'
import { approvalsPath } from './paths'
import { RejectModal } from './RejectModal'

/** An absence request, where the approver approves or rejects it. */
export function AbsenceApprovalPage() {
  const { id = '' } = useParams()
  const request = useQuery({ queryKey: absenceKeys.detail(id), queryFn: () => absencesApi.getById(id) })

  return (
    <Stack>
      <Group>
        <Button component={Link} to={approvalsPath} variant="subtle" leftSection={<IconArrowLeft size={16} />} px={0}>
          Do zatwierdzenia
        </Button>
      </Group>
      <QueryState query={request}>{(data) => <AbsenceReview request={data} />}</QueryState>
    </Stack>
  )
}

function AbsenceReview({ request }: { request: AbsenceRequest }) {
  const navigate = useNavigate()
  const [approving, setApproving] = useState(false)
  const [rejecting, setRejecting] = useState(false)
  // The list of pending requests says how much leave the employee has left.
  const pending = useQuery({
    queryKey: absenceKeys.pending,
    queryFn: absencesApi.getPending,
    enabled: request.canDecide,
  })
  const pendingRequest = pending.data?.find((p) => p.id === request.id)
  const remainingMinutes = pendingRequest?.remainingMinutes ?? null

  const invalidates = [absenceKeys.all, approvalKeys.all]
  const backToList = () => navigate(approvalsPath)
  const approve = useNotifyingMutation<void, AbsenceRequest>({
    mutationFn: () => absencesApi.approve(request.id),
    invalidates,
    successMessage: 'Zatwierdzono wniosek.',
    onSuccess: backToList,
    notifyOnError: true,
  })
  const reject = useNotifyingMutation({
    mutationFn: (comment: string) => absencesApi.reject(request.id, comment),
    invalidates,
    successMessage: 'Odrzucono wniosek.',
    onSuccess: backToList,
  })

  const period = formatDateRange(request.startDate, request.endDate)

  return (
    <>
      <Card withBorder radius="md">
        <Group justify="space-between" align="flex-start" mb="md">
          <div>
            <Group gap="xs">
              <Title order={2}>
                {absenceTypeLabels[request.type]}: {request.employee.name}
              </Title>
              <Badge color={absenceStatusColors[request.status]} variant="light">
                {absenceStatusLabels[request.status]}
              </Badge>
            </Group>
            <Text c="dimmed">{period}</Text>
          </div>
          {request.canDecide && (
            <Group gap="xs">
              <Button color="green" leftSection={<IconCheck size={16} />} onClick={() => setApproving(true)}>
                Zatwierdź
              </Button>
              <Button color="red" variant="light" leftSection={<IconX size={16} />} onClick={() => setRejecting(true)}>
                Odrzuć
              </Button>
            </Group>
          )}
        </Group>

        {request.status === 'Rejected' && request.decisionComment && (
          <Alert color="red" title="Powód odrzucenia" mb="md">
            <Text size="sm" style={{ whiteSpace: 'pre-wrap' }}>
              {request.decisionComment}
            </Text>
          </Alert>
        )}

        <SimpleGrid cols={{ base: 1, sm: 3 }}>
          <Field label="Pracownik">
            <EmployeeLink employee={request.employee} />
          </Field>
          <Field label="Dni robocze">
            <Text>
              {request.workingDays} ({formatHours(request.workingMinutes)})
            </Text>
          </Field>
          <Field label="Złożono">
            <Text>{formatTimestamp(request.createdAt)}</Text>
          </Field>
          {usesAnnualLeave(request.type) && pendingRequest && remainingMinutes !== null && (
            <Field label="Urlop pozostały po tym wniosku">
              <Text c={remainingMinutes < 0 ? 'red' : undefined}>
                {formatLeave(remainingMinutes, pendingRequest.dailyMinutes)}
              </Text>
            </Field>
          )}
          {request.decidedBy && (
            <Field label="Decyzja">
              <Text>
                {request.decidedBy.name}, {formatTimestamp(request.decidedAt)}
              </Text>
            </Field>
          )}
          {request.cancelledAt && (
            <Field label="Wycofano">
              <Text>{formatTimestamp(request.cancelledAt)}</Text>
            </Field>
          )}
        </SimpleGrid>

        {request.comment && (
          <Field label="Komentarz pracownika">
            <Text size="sm" mt={4} style={{ whiteSpace: 'pre-wrap' }}>
              {request.comment}
            </Text>
          </Field>
        )}
      </Card>

      <TeamAbsencesCard employee={request.employee} startDate={request.startDate} endDate={request.endDate} />

      <ConfirmDialog
        opened={approving}
        title="Zatwierdzić wniosek?"
        confirmLabel="Zatwierdź"
        confirmColor="green"
        loading={approve.isPending}
        onConfirm={() => approve.mutate()}
        onClose={() => setApproving(false)}
      >
        {absenceTypeLabels[request.type]}: {request.employee.name}, {period} (dni robocze: {request.workingDays},{' '}
        {formatHours(request.workingMinutes)}).
        Pracownik może wycofać zatwierdzoną nieobecność najpóźniej dzień przed jej rozpoczęciem.
      </ConfirmDialog>

      <RejectModal
        opened={rejecting}
        title="Odrzucić wniosek?"
        description="Napisz, dlaczego. Pracownik zobaczy komentarz przy swoim wniosku."
        loading={reject.isPending}
        error={reject.error}
        onSubmit={(comment) => reject.mutate(comment)}
        onClose={() => {
          setRejecting(false)
          reject.reset()
        }}
      />
    </>
  )
}
