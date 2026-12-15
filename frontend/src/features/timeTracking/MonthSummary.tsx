import { Card, Group, Progress, SimpleGrid, Text, Title, Tooltip } from '@mantine/core'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Field } from '../../components/Field'
import { QueryState } from '../../pages/QueryState'
import { formatHours, formatWorkingTime } from '../absences/absenceTypes'
import { monthName } from '../settlementPeriods/periodStatus'
import { timeTrackingApi, timeTrackingKeys, type MonthlyWorkTime } from './api'
import { monthProgress } from './monthWorkTime'

/**
 * The signed-in employee's month: their norm (scaled by their working time), the approved absences
 * that lower it, and the time worked so far.
 */
export function MonthSummary({ year, month }: { year: number; month: number }) {
  const query = useQuery({
    queryKey: timeTrackingKeys.month(year, month),
    queryFn: () => timeTrackingApi.getMonth(year, month),
    placeholderData: keepPreviousData,
  })

  return (
    <Card withBorder radius="md">
      <QueryState query={query}>{(data) => <Summary data={data} />}</QueryState>
    </Card>
  )
}

function Summary({ data }: { data: MonthlyWorkTime }) {
  const { toWorkMinutes, workedMinutes, differenceMinutes } = monthProgress(data)
  const partTime = data.workingTimeNumerator !== data.workingTimeDenominator
  const share = toWorkMinutes > 0 ? Math.min(100, (workedMinutes / toWorkMinutes) * 100) : 100

  return (
    <>
      <Group justify="space-between" mb="sm">
        <Title order={4}>
          {monthName(data.month)} {data.year}
        </Title>
        <Text size="sm" c="dimmed">
          {formatWorkingTime(data.workingTimeNumerator, data.workingTimeDenominator)} · dni robocze: {data.workingDays}
        </Text>
      </Group>
      <SimpleGrid cols={{ base: 2, sm: 4 }} mb="sm">
        <Field label={partTime ? 'Wymiar czasu pracy (etat)' : 'Wymiar czasu pracy'}>
          <Text fw={700}>{formatHours(data.normMinutes)}</Text>
        </Field>
        <Field label="Nieobecności">
          <Text fw={700}>{data.absenceMinutes > 0 ? `-${formatHours(data.absenceMinutes)}` : '—'}</Text>
        </Field>
        <Field label="Do przepracowania">
          <Text fw={700}>{formatHours(toWorkMinutes)}</Text>
        </Field>
        <Field label="Przepracowano">
          <Text fw={700} c={differenceMinutes >= 0 ? 'green' : undefined}>
            {formatHours(workedMinutes)}
          </Text>
        </Field>
      </SimpleGrid>
      <Tooltip
        label={
          differenceMinutes >= 0
            ? `Ponad wymiar: ${formatHours(differenceMinutes)}`
            : `Pozostało do przepracowania: ${formatHours(-differenceMinutes)}`
        }
      >
        <Progress value={share} color={differenceMinutes >= 0 ? 'green' : 'blue'} aria-label="Przepracowany czas" />
      </Tooltip>
    </>
  )
}
