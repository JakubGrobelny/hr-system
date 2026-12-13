import { Button, Card, Group, Stack, Text, Title } from '@mantine/core'
import { IconPlus } from '@tabler/icons-react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { useYearParam } from '../../components/useYearParam'
import { YearSwitcher } from '../../components/YearSwitcher'
import { formatDateRange } from '../../format'
import { QueryState } from '../../pages/QueryState'
import { approvalKeys } from '../approvals/api'
import { businessToday } from '../timeTracking/week'
import { absenceTypeLabels } from './absenceTypes'
import { AbsenceRequestModal } from './AbsenceRequestModal'
import { AbsenceRequestTable } from './AbsenceRequestTable'
import { absenceKeys, absencesApi, type AbsenceRequest } from './api'
import { LeaveBalanceCard } from './LeaveBalanceCard'

/**
 * The signed-in employee's absences in a year: the annual leave left, the requests and new
 * requests. The year lives in the URL.
 */
export function AbsencesPage() {
  const today = businessToday()
  const currentYear = Number(today.slice(0, 4))
  const [year, setYear] = useYearParam(currentYear)

  const balance = useQuery({
    queryKey: absenceKeys.balance(year),
    queryFn: () => absencesApi.getBalance(year),
    placeholderData: keepPreviousData,
  })
  const requests = useQuery({
    queryKey: absenceKeys.mine(year),
    queryFn: () => absencesApi.getMine(year),
    placeholderData: keepPreviousData,
  })

  const [creating, setCreating] = useState(false)
  const [cancelling, setCancelling] = useState<AbsenceRequest | null>(null)
  const cancel = useNotifyingMutation({
    mutationFn: (request: AbsenceRequest) => absencesApi.cancel(request.id),
    invalidates: [absenceKeys.all, approvalKeys.all],
    successMessage: 'Wycofano wniosek.',
    onSuccess: () => setCancelling(null),
    notifyOnError: true,
  })

  return (
    <Stack>
      <Group justify="space-between" align="flex-start">
        <div>
          <Title order={2}>Nieobecności</Title>
          <Text c="dimmed" size="sm">
            Wnioski rozpatruje bezpośredni przełożony, a w razie jego braku dział HR. Dni z wniosków czekających na
            decyzję są już odliczone od pozostałego urlopu.
          </Text>
        </div>
        <Button leftSection={<IconPlus size={16} />} onClick={() => setCreating(true)}>
          Nowy wniosek
        </Button>
      </Group>

      <YearSwitcher year={year} currentYear={currentYear} onChange={setYear} />

      <QueryState query={balance}>{(data) => <LeaveBalanceCard balance={data} />}</QueryState>

      <Card withBorder radius="md" p={0}>
        <Title order={4} p="md">
          Wnioski
        </Title>
        <QueryState query={requests}>
          {(data) => (
            <AbsenceRequestTable
              requests={data}
              onCancel={setCancelling}
              emptyText={`Brak wniosków o nieobecność rozpoczynającą się w ${year} r.`}
            />
          )}
        </QueryState>
      </Card>

      <AbsenceRequestModal
        opened={creating}
        onClose={() => setCreating(false)}
        initialDate={year === currentYear ? today : `${year}-01-01`}
        // Show the year of the new request, which may be another than the one on the screen.
        onCreated={(request) => setYear(Number(request.startDate.slice(0, 4)))}
      />

      <ConfirmDialog
        opened={cancelling !== null}
        title="Wycofać wniosek?"
        confirmLabel="Wycofaj"
        loading={cancel.isPending}
        onConfirm={() => cancelling && cancel.mutate(cancelling)}
        onClose={() => setCancelling(null)}
      >
        {cancelling && (
          <>
            {absenceTypeLabels[cancelling.type]}, {formatDateRange(cancelling.startDate, cancelling.endDate)}.{' '}
            {cancelling.status === 'Approved'
              ? 'Wniosek jest już zatwierdzony: przełożony dostanie powiadomienie, że nieobecność została wycofana.'
              : 'Wniosek zniknie z listy oczekujących na decyzję przełożonego.'}
          </>
        )}
      </ConfirmDialog>
    </Stack>
  )
}
