import { Stack, Text, Title } from '@mantine/core'
import { useSearchParams } from 'react-router'
import { MonthSummary } from './MonthSummary'
import { monthOfWeek } from './monthWorkTime'
import { TimerBar } from './TimerBar'
import { TimesheetWeek } from './TimesheetWeek'
import { businessToday, isIsoDate, startOfWeek } from './week'

export function TimeTrackingPage() {
  // The month of the week the timesheet shows (see TimesheetWeek).
  const [params] = useSearchParams()
  const weekParam = params.get('week')
  const monday = startOfWeek(isIsoDate(weekParam) ? weekParam : businessToday())
  const { year, month } = monthOfWeek(monday)

  return (
    <Stack>
      <div>
        <Title order={2}>Czas pracy</Title>
        <Text c="dimmed" size="sm">
          Godziny są podawane w czasie polskim. Timer działający po północy jest dzielony na wpisy dla każdego dnia.
        </Text>
      </div>
      <TimerBar />
      <MonthSummary year={year} month={month} />
      <TimesheetWeek />
    </Stack>
  )
}
