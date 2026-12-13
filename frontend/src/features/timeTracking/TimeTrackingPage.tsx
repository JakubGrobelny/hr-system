import { Stack, Text, Title } from '@mantine/core'
import { TimerBar } from './TimerBar'
import { TimesheetWeek } from './TimesheetWeek'

export function TimeTrackingPage() {
  return (
    <Stack>
      <div>
        <Title order={2}>Czas pracy</Title>
        <Text c="dimmed" size="sm">
          Godziny są podawane w czasie polskim. Timer działający po północy jest dzielony na wpisy dla każdego dnia.
        </Text>
      </div>
      <TimerBar />
      <TimesheetWeek />
    </Stack>
  )
}
