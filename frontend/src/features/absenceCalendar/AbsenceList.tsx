import { Anchor, Box, Group, Stack, Text } from '@mantine/core'
import { Link } from 'react-router'
import { useAuth } from '../../auth/AuthContext'
import { EmployeeLink } from '../organization/EmployeeTable'
import { absenceStyle, describeAbsence } from './absenceDisplay'
import { absenceLink, type ListedAbsence } from './calendarMonth'

/** Absences of several people, one a line: who, what (if the user may see it) and when. */
export function AbsenceList({ items, emptyText }: { items: readonly ListedAbsence[]; emptyText: string }) {
  const { user } = useAuth()
  if (items.length === 0) {
    return (
      <Text size="sm" c="dimmed">
        {emptyText}
      </Text>
    )
  }

  return (
    <Stack gap={6}>
      {items.map(({ row, absence }) => {
        const link = absenceLink(row, absence, user?.employeeId)
        return (
          <Group key={absence.id} gap="sm" wrap="nowrap" align="baseline">
            <Box w={12} h={12} style={{ ...absenceStyle(absence.type, absence.status), borderRadius: 3, flexShrink: 0 }} />
            <Text size="sm" fw={500} style={{ whiteSpace: 'nowrap' }}>
              <EmployeeLink employee={row.employee} />
            </Text>
            <Text size="sm" c="dimmed">
              {describeAbsence(absence)}
            </Text>
            {link && (
              <Anchor component={Link} to={link} size="xs" style={{ whiteSpace: 'nowrap' }}>
                Wniosek
              </Anchor>
            )}
          </Group>
        )
      })}
    </Stack>
  )
}
