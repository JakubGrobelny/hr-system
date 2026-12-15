import { Badge, Card, Group, Progress, SimpleGrid, Stack, Text, Title, Tooltip } from '@mantine/core'
import { Field } from '../../components/Field'
import { formatDate } from '../../format'
import {
  entitlementBasisLabels,
  formatDays,
  formatDaysOff,
  formatHours,
  formatLeave,
  formatWorkingTime,
} from './absenceTypes'
import type { LeaveBalance } from './api'

/** How the entitlement was computed, in words. */
function entitlementExplanation(balance: LeaveBalance): string {
  const { annualDays, months, entitledDays, entitledMinutes, entitledMinutesAtYearEnd, asOf } = balance
  const { workingTimeNumerator: numerator, workingTimeDenominator: denominator } = balance
  const partTime = numerator !== denominator
  const fraction = partTime ? ` × ${numerator}/${denominator} etatu` : ''
  const result = `${formatDays(entitledDays)} po 8 h, czyli ${formatHours(entitledMinutes)}`

  switch (balance.basis) {
    case 'Full':
      return partTime
        ? `${entitlementBasisLabels.Full}: ${annualDays} dni${fraction}, w zaokrągleniu w górę: ${result}.`
        : `${entitlementBasisLabels.Full}: ${result}.`
    case 'Prorated':
      return `${entitlementBasisLabels.Prorated}: ${months}/12 z ${annualDays} dni${fraction}, w zaokrągleniu w górę: ${result}.`
    case 'Accruing':
      return (
        `${entitlementBasisLabels.Accruing}: 1/12 z ${annualDays} dni${fraction} za każdy miesiąc. ` +
        `Przepracowane miesiące do ${formatDate(asOf)}: ${months}, nabyty urlop: ${formatHours(entitledMinutes)}, ` +
        `do końca roku: ${formatHours(entitledMinutesAtYearEnd)}.`
      )
    case 'NotEmployed':
      return `${entitlementBasisLabels.NotEmployed}.`
  }
}

/** Leave in hours, with the days off it gives below. */
function Amount({
  minutes,
  dailyMinutes,
  signed = false,
  color,
}: {
  minutes: number
  dailyMinutes: number
  signed?: boolean
  color?: string
}) {
  const plus = signed && minutes > 0 ? '+' : ''
  return (
    <>
      <Text size="xl" fw={700} c={color}>
        {plus}
        {formatHours(minutes)}
      </Text>
      <Text size="xs" c="dimmed">
        {plus}
        {formatDaysOff(minutes, dailyMinutes)}
      </Text>
    </>
  )
}

/**
 * The annual leave of a year: what is due, used, waiting for a decision and left. Leave is counted
 * in hours; the days below are the employee's working days it covers.
 */
export function LeaveBalanceCard({ balance, title }: { balance: LeaveBalance; title?: string }) {
  const { dailyMinutes } = balance
  const available = balance.entitledMinutes + balance.adjustmentMinutes
  const share = (minutes: number) => (available > 0 ? Math.min(100, (minutes / available) * 100) : 0)
  const reachesHigherEntitlement =
    balance.higherEntitlementFrom.startsWith(String(balance.year)) && balance.higherEntitlementFrom > balance.asOf
  const partTime = balance.workingTimeNumerator !== balance.workingTimeDenominator

  return (
    <Card withBorder radius="md">
      <Stack gap="md">
        <Group justify="space-between" align="flex-start" wrap="nowrap">
          <div>
            <Title order={4}>{title ?? `Urlop wypoczynkowy ${balance.year}`}</Title>
            <Text size="sm" c="dimmed">
              {entitlementExplanation(balance)}
            </Text>
            {partTime && (
              <Text size="sm" c="dimmed">
                Dzień wolny zużywa tyle godzin urlopu, ile trwa dzień pracy: {formatHours(dailyMinutes)}.
              </Text>
            )}
            {reachesHigherEntitlement && (
              <Text size="sm" c="dimmed">
                Od {formatDate(balance.higherEntitlementFrom)} staż pracy wyniesie 10 lat, a wymiar urlopu: 26 dni.
              </Text>
            )}
          </div>
          <Stack gap={4} align="flex-end">
            <Badge variant="light" size="lg">
              {balance.annualDays} dni rocznie
            </Badge>
            {partTime && (
              <Badge variant="light" color="grape">
                {formatWorkingTime(balance.workingTimeNumerator, balance.workingTimeDenominator)}
              </Badge>
            )}
          </Stack>
        </Group>

        <SimpleGrid cols={{ base: 2, sm: 5 }}>
          <Field label="Przysługuje">
            <Amount minutes={balance.entitledMinutes} dailyMinutes={dailyMinutes} />
          </Field>
          <Field label="Korekty kadrowe">
            <Amount minutes={balance.adjustmentMinutes} dailyMinutes={dailyMinutes} signed />
          </Field>
          <Field label="Wykorzystano">
            <Amount minutes={balance.usedMinutes} dailyMinutes={dailyMinutes} />
          </Field>
          <Field label="Czeka na decyzję">
            <Amount minutes={balance.pendingMinutes} dailyMinutes={dailyMinutes} />
          </Field>
          <Field label="Pozostało">
            <Amount
              minutes={balance.remainingMinutes}
              dailyMinutes={dailyMinutes}
              color={balance.remainingMinutes < 0 ? 'red' : 'blue'}
            />
          </Field>
        </SimpleGrid>

        <Progress.Root size="lg" aria-label="Wykorzystanie urlopu">
          <Tooltip label={`Wykorzystano: ${formatLeave(balance.usedMinutes, dailyMinutes)}`}>
            <Progress.Section value={share(balance.usedMinutes)} color="blue" />
          </Tooltip>
          <Tooltip label={`Czeka na decyzję: ${formatLeave(balance.pendingMinutes, dailyMinutes)}`}>
            <Progress.Section value={share(balance.pendingMinutes)} color="yellow" />
          </Tooltip>
        </Progress.Root>

        <Group gap="xl">
          <Text size="sm">
            Urlop na żądanie (w ramach urlopu wypoczynkowego): {balance.onDemandDays} z {balance.onDemandLimit} dni
          </Text>
          <Text size="sm">
            Opieka nad dzieckiem: {balance.childCareDays} z {balance.childCareLimit} dni
          </Text>
        </Group>
      </Stack>
    </Card>
  )
}
