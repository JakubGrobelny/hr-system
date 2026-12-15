import { Box, Button, Card, Group, Stack, Text, Title } from '@mantine/core'
import { IconUserPlus } from '@tabler/icons-react'
import { useState } from 'react'
import { QueryState } from '../../pages/QueryState'
import { useMyDeputies } from './api'
import { DeputyAssignmentModal } from './DeputyAssignmentModal'
import { DeputyAssignmentTable } from './DeputyAssignmentTable'

/**
 * The signed-in user's current and upcoming deputies, for managers, and the people the user stands in
 * for. Shown on the approvals page; nothing is shown to someone who neither has nor is a deputy.
 */
export function DeputiesCard() {
  const deputies = useMyDeputies()
  const [assigning, setAssigning] = useState(false)

  return (
    <QueryState query={deputies}>
      {({ canAssign, asPrincipal, asDeputy }) =>
        !canAssign && asPrincipal.length === 0 && asDeputy.length === 0 ? null : (
          <Stack>
            {(canAssign || asPrincipal.length > 0) && (
              <Card withBorder radius="md" p={0}>
                <Group justify="space-between" p="md">
                  <div>
                    <Title order={4}>Twoi zastępcy</Title>
                    <Text size="sm" c="dimmed">
                      Na czas Twojej nieobecności zastępca zatwierdza wnioski Twoich podwładnych.
                    </Text>
                  </div>
                  {canAssign && (
                    <Button leftSection={<IconUserPlus size={16} />} onClick={() => setAssigning(true)}>
                      Wyznacz zastępcę
                    </Button>
                  )}
                </Group>
                <DeputyAssignmentTable
                  assignments={asPrincipal}
                  emptyText="Nie masz wyznaczonego zastępcy."
                  showDeputy
                />
              </Card>
            )}

            {asDeputy.length > 0 && (
              <Card withBorder radius="md" p={0}>
                <Box p="md">
                  <Title order={4}>Zastępujesz</Title>
                  <Text size="sm" c="dimmed">
                    W tych okresach zatwierdzasz wnioski podwładnych osób, które zastępujesz.
                  </Text>
                </Box>
                <DeputyAssignmentTable assignments={asDeputy} emptyText="" showPrincipal />
              </Card>
            )}

            <DeputyAssignmentModal opened={assigning} onClose={() => setAssigning(false)} />
          </Stack>
        )
      }
    </QueryState>
  )
}
