import { ActionIcon, Badge, Button, Card, Group, Stack, Table, Text, Title } from '@mantine/core'
import { IconChevronLeft, IconChevronRight, IconLock } from '@tabler/icons-react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { formatDate, formatTimestamp } from '../../format'
import { QueryState } from '../../pages/QueryState'
import { calendarKeys } from '../calendar/api'
import { timeTrackingKeys } from '../timeTracking/api'
import { businessToday } from '../timeTracking/week'
import { firstYear, lastYear, settlementPeriodKeys, settlementPeriodsApi, type SettlementPeriod } from './api'
import { closeBlockers, monthName, periodState, periodStateColors, periodStateLabels } from './periodStatus'

/**
 * Settlement periods of a year (calendar months) with their working time norms, where an
 * administrator closes the months that have ended. The year lives in the URL.
 */
export function SettlementPeriodsPage() {
  const [params, setParams] = useSearchParams()
  const today = businessToday()
  const currentYear = Number(today.slice(0, 4))
  const yearParam = Number(params.get('year'))
  const year = Number.isInteger(yearParam) && yearParam >= firstYear && yearParam <= lastYear ? yearParam : currentYear

  const periods = useQuery({
    queryKey: settlementPeriodKeys.year(year),
    queryFn: () => settlementPeriodsApi.getYear(year),
    placeholderData: keepPreviousData,
  })
  const [closing, setClosing] = useState<SettlementPeriod | null>(null)
  const close = useNotifyingMutation({
    mutationFn: settlementPeriodsApi.close,
    // Closed days show up in the calendar and lock time entries.
    invalidates: [settlementPeriodKeys.all, calendarKeys.all, timeTrackingKeys.all],
    successMessage: 'Zamknięto okres rozliczeniowy.',
    onSuccess: () => setClosing(null),
    notifyOnError: true,
  })

  const goToYear = (next: number) =>
    setParams(
      (current) => {
        const nextParams = new URLSearchParams(current)
        if (next === currentYear) nextParams.delete('year')
        else nextParams.set('year', String(next))
        return nextParams
      },
      { replace: true },
    )

  return (
    <Stack>
      <div>
        <Title order={2}>Okresy rozliczeniowe</Title>
        <Text c="dimmed" size="sm">
          Okresem rozliczeniowym jest miesiąc kalendarzowy. Wymiar czasu pracy pełnego etatu (art. 130 Kodeksu pracy) to
          8 godzin za każdy dzień od poniedziałku do piątku, pomniejszone o 8 godzin za każde święto przypadające w innym
          dniu niż niedziela. Zamknięcie okresu blokuje wpisy czasu pracy z jego dni i jest nieodwracalne.
        </Text>
      </div>

      <Card withBorder radius="md" p={0}>
        <Group gap="xs" p="md">
          <ActionIcon
            variant="default"
            aria-label="Poprzedni rok"
            disabled={year <= firstYear}
            onClick={() => goToYear(year - 1)}
          >
            <IconChevronLeft size={16} />
          </ActionIcon>
          <Text fw={600} miw={60} ta="center">
            {year}
          </Text>
          <ActionIcon
            variant="default"
            aria-label="Następny rok"
            disabled={year >= lastYear}
            onClick={() => goToYear(year + 1)}
          >
            <IconChevronRight size={16} />
          </ActionIcon>
          {year !== currentYear && (
            <Button variant="subtle" size="xs" onClick={() => goToYear(currentYear)}>
              Bieżący rok
            </Button>
          )}
        </Group>

        <QueryState query={periods}>
          {(data) => (
            <Table.ScrollContainer minWidth={820}>
              <Table verticalSpacing="sm" style={{ opacity: periods.isPlaceholderData ? 0.6 : 1 }}>
                <Table.Thead>
                  <Table.Tr>
                    <Table.Th>Miesiąc</Table.Th>
                    <Table.Th ta="right">Dni robocze</Table.Th>
                    <Table.Th ta="right">Wymiar</Table.Th>
                    <Table.Th>Święta</Table.Th>
                    <Table.Th>Status</Table.Th>
                    <Table.Th />
                  </Table.Tr>
                </Table.Thead>
                <Table.Tbody>
                  {data.map((period) => (
                    <PeriodRow key={period.month} period={period} today={today} onClose={() => setClosing(period)} />
                  ))}
                </Table.Tbody>
                <Table.Tfoot>
                  <Table.Tr>
                    <Table.Th>Razem</Table.Th>
                    <Table.Th ta="right">{data.reduce((sum, period) => sum + period.workingDays, 0)}</Table.Th>
                    <Table.Th ta="right">{data.reduce((sum, period) => sum + period.normHours, 0)} h</Table.Th>
                    <Table.Th colSpan={3} />
                  </Table.Tr>
                </Table.Tfoot>
              </Table>
            </Table.ScrollContainer>
          )}
        </QueryState>
      </Card>

      <ConfirmDialog
        opened={closing !== null}
        title={closing ? `Zamknąć okres: ${monthName(closing.month)} ${closing.year}?` : ''}
        confirmLabel="Zamknij okres"
        loading={close.isPending}
        onConfirm={() => closing && close.mutate(closing)}
        onClose={() => setClosing(null)}
      >
        Wpisów czasu pracy z tego miesiąca nie będzie można dodawać, zmieniać ani usuwać, a timesheetów tygodni leżących
        w całości w zamkniętych okresach – wysyłać. Zamknięcia nie można cofnąć.
      </ConfirmDialog>
    </Stack>
  )
}

function PeriodRow({ period, today, onClose }: { period: SettlementPeriod; today: string; onClose: () => void }) {
  const state = periodState(period, today)
  const blockers = state === 'open' ? closeBlockers(period) : []

  return (
    <Table.Tr>
      <Table.Td>
        <Text fw={500}>{monthName(period.month)}</Text>
      </Table.Td>
      <Table.Td ta="right">{period.workingDays}</Table.Td>
      <Table.Td ta="right">{period.normHours} h</Table.Td>
      <Table.Td>
        {period.holidays.length === 0 ? (
          <Text size="sm" c="dimmed">
            —
          </Text>
        ) : (
          period.holidays.map((holiday) => (
            <Text key={holiday.date} size="xs">
              {formatDate(holiday.date).slice(0, 5)} {holiday.name}
            </Text>
          ))
        )}
      </Table.Td>
      <Table.Td>
        <Badge color={periodStateColors[state]} variant="light">
          {periodStateLabels[state]}
        </Badge>
        {period.closedAt && (
          <Text size="xs" c="dimmed" mt={4}>
            {period.closedBy?.name}, {formatTimestamp(period.closedAt)}
          </Text>
        )}
        {blockers.map((blocker) => (
          <Text key={blocker} size="xs" c="orange" mt={4}>
            {blocker}
          </Text>
        ))}
      </Table.Td>
      <Table.Td ta="right">
        {state === 'open' && (
          <Button
            size="xs"
            variant="light"
            color="red"
            leftSection={<IconLock size={14} />}
            disabled={!period.canClose}
            onClick={onClose}
          >
            Zamknij
          </Button>
        )}
      </Table.Td>
    </Table.Tr>
  )
}
