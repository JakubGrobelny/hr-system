import { Badge, Tooltip } from '@mantine/core'
import { IconLock } from '@tabler/icons-react'
import type { CalendarDay } from './api'

/** Marks a public holiday and a day of a closed settlement period. */
export function CalendarDayBadges({ day }: { day: CalendarDay | undefined }) {
  return (
    <>
      {day?.holiday && (
        <Badge size="xs" variant="light" color="red">
          {day.holiday}
        </Badge>
      )}
      {day?.isPeriodClosed && (
        <Tooltip label="Okres rozliczeniowy jest zamknięty – wpisów z tego dnia nie można zmieniać.">
          <Badge size="xs" variant="light" color="gray" leftSection={<IconLock size={10} />}>
            Okres zamknięty
          </Badge>
        </Tooltip>
      )}
    </>
  )
}
