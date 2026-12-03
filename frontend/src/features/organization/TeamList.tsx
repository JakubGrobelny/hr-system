import { Anchor, Badge, Card, Group, SimpleGrid, Text } from '@mantine/core'
import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { QueryState } from '../../pages/QueryState'
import { organizationApi, organizationKeys } from './api'
import { teamMembersPath } from './paths'

function membersLabel(count: number): string {
  if (count === 1) return '1 osoba'
  const lastDigit = count % 10
  const lastTwoDigits = count % 100
  const few = lastDigit >= 2 && lastDigit <= 4 && (lastTwoDigits < 12 || lastTwoDigits > 14)
  return `${count} ${few ? 'osoby' : 'osób'}`
}

/** Teams with their size; each links to the directory filtered to its members. */
export function TeamList() {
  const teams = useQuery({ queryKey: organizationKeys.teams, queryFn: organizationApi.getTeams })

  return (
    <QueryState query={teams}>
      {(data) =>
        data.length === 0 ? (
          <Text c="dimmed">Nie zdefiniowano jeszcze zespołów.</Text>
        ) : (
          <SimpleGrid cols={{ base: 1, sm: 2, lg: 3 }}>
            {data.map((team) => (
              <Card key={team.id} withBorder radius="md">
                <Group justify="space-between" mb="xs" wrap="nowrap">
                  <Text fw={500}>{team.name}</Text>
                  <Badge variant="light">{membersLabel(team.memberCount)}</Badge>
                </Group>
                <Text size="sm" c="dimmed" mb="sm">
                  {team.description ?? 'Brak opisu.'}
                </Text>
                {team.memberCount > 0 && (
                  <Anchor component={Link} to={teamMembersPath(team.id)} size="sm">
                    Pokaż członków zespołu
                  </Anchor>
                )}
              </Card>
            ))}
          </SimpleGrid>
        )
      }
    </QueryState>
  )
}
