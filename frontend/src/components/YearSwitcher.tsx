import { ActionIcon, Button, Group, Text } from '@mantine/core'
import { IconChevronLeft, IconChevronRight } from '@tabler/icons-react'
import { firstYear, lastYear } from '../features/calendar/api'

interface YearSwitcherProps {
  year: number
  /** The year "Bieżący rok" goes back to. */
  currentYear: number
  onChange: (year: number) => void
}

/** Previous and next year buttons around the shown year, within the years the server supports. */
export function YearSwitcher({ year, currentYear, onChange }: YearSwitcherProps) {
  return (
    <Group gap="xs">
      <ActionIcon
        variant="default"
        aria-label="Poprzedni rok"
        disabled={year <= firstYear}
        onClick={() => onChange(year - 1)}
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
        onClick={() => onChange(year + 1)}
      >
        <IconChevronRight size={16} />
      </ActionIcon>
      {year !== currentYear && (
        <Button variant="subtle" size="xs" onClick={() => onChange(currentYear)}>
          Bieżący rok
        </Button>
      )}
    </Group>
  )
}
