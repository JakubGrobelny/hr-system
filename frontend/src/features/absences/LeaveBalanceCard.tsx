import { Badge, Card, Group, Progress, SimpleGrid, Stack, Text, Title, Tooltip } from '@mantine/core'
import { Field } from '../../components/Field'
import { formatDate } from '../../format'
import { entitlementBasisLabels, formatDays } from './absenceTypes'
import type { LeaveBalance } from './api'

/** How the entitlement was computed, in words. */
function entitlementExplanation(balance: LeaveBalance): string {
  const { annualDays, months, entitledDays, entitledDaysAtYearEnd, asOf } = balance
  switch (balance.basis) {
    case 'Full':
      return `${entitlementBasisLabels.Full}: ${formatDays(annualDays)}.`
    case 'Prorated':
      return `${entitlementBasisLabels.Prorated}: ${months}/12 z ${annualDays} dni, w zaokrągleniu w górę.`
    case 'Accruing':
      return (
        `${entitlementBasisLabels.Accruing}: 1/12 z ${annualDays} dni za każdy miesiąc. ` +
        `Przepracowane miesiące do ${formatDate(asOf)}: ${months}, nabyty urlop: ${formatDays(entitledDays)}, ` +
        `do końca roku: ${formatDays(entitledDaysAtYearEnd)}.`
      )
    case 'NotEmployed':
      return `${entitlementBasisLabels.NotEmployed}.`
  }
}

/** The annual leave of a year: what is due, used, waiting for a decision and left. */
export function LeaveBalanceCard({ balance, title }: { balance: LeaveBalance; title?: string }) {
  const available = balance.entitledDays + balance.adjustmentDays
  const share = (days: number) => (available > 0 ? Math.min(100, (days / available) * 100) : 0)
  const reachesHigherEntitlement =
    balance.higherEntitlementFrom.startsWith(String(balance.year)) && balance.higherEntitlementFrom > balance.asOf

  return (
    <Card withBorder radius="md">
      <Stack gap="md">
        <Group justify="space-between" align="flex-start">
          <div>
            <Title order={4}>{title ?? `Urlop wypoczynkowy ${balance.year}`}</Title>
            <Text size="sm" c="dimmed">
              {entitlementExplanation(balance)}
            </Text>
            {reachesHigherEntitlement && (
              <Text size="sm" c="dimmed">
                Od {formatDate(balance.higherEntitlementFrom)} staż pracy wyniesie 10 lat, a wymiar urlopu: 26 dni.
              </Text>
            )}
          </div>
          <Badge variant="light" size="lg">
            {balance.annualDays} dni rocznie
          </Badge>
        </Group>

        <SimpleGrid cols={{ base: 2, sm: 5 }}>
          <Field label="Przysługuje">
            <Text size="xl" fw={700}>
              {balance.entitledDays}
            </Text>
          </Field>
          <Field label="Korekty kadrowe">
            <Text size="xl" fw={700}>
              {balance.adjustmentDays > 0 ? `+${balance.adjustmentDays}` : balance.adjustmentDays}
            </Text>
          </Field>
          <Field label="Wykorzystano">
            <Text size="xl" fw={700}>
              {balance.usedDays}
            </Text>
          </Field>
          <Field label="Czeka na decyzję">
            <Text size="xl" fw={700}>
              {balance.pendingDays}
            </Text>
          </Field>
          <Field label="Pozostało">
            <Text size="xl" fw={700} c={balance.remainingDays < 0 ? 'red' : 'blue'}>
              {balance.remainingDays}
            </Text>
          </Field>
        </SimpleGrid>

        <Progress.Root size="lg" aria-label="Wykorzystanie urlopu">
          <Tooltip label={`Wykorzystano: ${formatDays(balance.usedDays)}`}>
            <Progress.Section value={share(balance.usedDays)} color="blue" />
          </Tooltip>
          <Tooltip label={`Czeka na decyzję: ${formatDays(balance.pendingDays)}`}>
            <Progress.Section value={share(balance.pendingDays)} color="yellow" />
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
