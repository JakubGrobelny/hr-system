import { Button, Card, Checkbox, Group, Stack, Text } from '@mantine/core'
import { IconUserPlus } from '@tabler/icons-react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { QueryState } from '../../pages/QueryState'
import { deputiesApi, deputyKeys } from '../deputies/api'
import { DeputyAssignmentModal } from '../deputies/DeputyAssignmentModal'
import { DeputyAssignmentTable } from '../deputies/DeputyAssignmentTable'

/** All deputy assignments: HR assigns deputies to any manager and revokes them. */
export function DeputiesPanel() {
  const [includePast, setIncludePast] = useState(false)
  const [assigning, setAssigning] = useState(false)
  const assignments = useQuery({
    queryKey: deputyKeys.list(includePast),
    queryFn: () => deputiesApi.getAll(includePast),
    placeholderData: keepPreviousData,
  })

  return (
    <Stack>
      <Group justify="space-between">
        <Text size="sm" c="dimmed" maw={640}>
          Zastępca zatwierdza w swoim okresie timesheety i wnioski o nieobecność bezpośrednich podwładnych osoby
          zastępowanej. Zastępstw nie można zmieniać ani usuwać – można je odwołać.
        </Text>
        <Button leftSection={<IconUserPlus size={16} />} onClick={() => setAssigning(true)}>
          Wyznacz zastępcę
        </Button>
      </Group>
      <Checkbox
        label="Pokaż zakończone i odwołane"
        checked={includePast}
        onChange={(event) => setIncludePast(event.currentTarget.checked)}
      />

      <Card withBorder radius="md" p={0} pt="md">
        <QueryState query={assignments}>
          {(data) => (
            <DeputyAssignmentTable
              assignments={data}
              emptyText={includePast ? 'Brak zastępstw.' : 'Brak trwających i zaplanowanych zastępstw.'}
              showPrincipal
              showDeputy
            />
          )}
        </QueryState>
      </Card>

      <DeputyAssignmentModal opened={assigning} onClose={() => setAssigning(false)} choosePrincipal />
    </Stack>
  )
}
