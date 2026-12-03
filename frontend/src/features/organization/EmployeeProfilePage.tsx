import { Anchor, Avatar, Badge, Button, Card, Group, SimpleGrid, Stack, Text, Title } from '@mantine/core'
import { IconArrowLeft, IconMail } from '@tabler/icons-react'
import { useQuery } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { Link, useParams } from 'react-router'
import { QueryState } from '../../pages/QueryState'
import { employeeKeys, employeesApi, fullName, type Employee } from '../employees/api'
import { EmployeeTable, EmployeeLink } from './EmployeeTable'
import { teamMembersPath } from './paths'

/** Basic profile of any employee: name, position, team, manager and direct reports. */
export function EmployeeProfilePage() {
  const { id = '' } = useParams()
  const employee = useQuery({ queryKey: employeeKeys.detail(id), queryFn: () => employeesApi.getById(id) })

  return (
    <Stack>
      <Group>
        <Button component={Link} to="/organization" variant="subtle" leftSection={<IconArrowLeft size={16} />} px={0}>
          Struktura organizacyjna
        </Button>
      </Group>
      <QueryState query={employee}>{(data) => <Profile employee={data} />}</QueryState>
    </Stack>
  )
}

function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div>
      <Text size="xs" c="dimmed" tt="uppercase" fw={700}>
        {label}
      </Text>
      {children}
    </div>
  )
}

function Profile({ employee }: { employee: Employee }) {
  const reports = useQuery({
    queryKey: employeeKeys.search({ managerId: employee.id }),
    queryFn: () => employeesApi.search({ managerId: employee.id }),
  })

  return (
    <>
      <Card withBorder radius="md">
        <Group mb="lg">
          <Avatar size="lg" radius="xl" color="blue">
            {employee.firstName[0]}
            {employee.lastName[0]}
          </Avatar>
          <div>
            <Group gap="xs">
              <Title order={2}>{fullName(employee)}</Title>
              {!employee.isActive && (
                <Badge color="gray" variant="light">
                  Były pracownik
                </Badge>
              )}
            </Group>
            <Anchor href={`mailto:${employee.email}`} size="sm">
              <Group gap={4}>
                <IconMail size={14} />
                {employee.email}
              </Group>
            </Anchor>
          </div>
        </Group>
        <SimpleGrid cols={{ base: 1, sm: 3 }}>
          <Field label="Stanowisko">
            <Text>{employee.position?.name ?? '—'}</Text>
          </Field>
          <Field label="Zespół">
            {employee.team ? (
              <Anchor component={Link} to={teamMembersPath(employee.team.id)}>
                {employee.team.name}
              </Anchor>
            ) : (
              <Text>—</Text>
            )}
          </Field>
          <Field label="Przełożony">
            <EmployeeLink employee={employee.manager} />
          </Field>
        </SimpleGrid>
      </Card>

      <Card withBorder radius="md" p={0}>
        <Title order={4} p="md">
          Podwładni
        </Title>
        <QueryState query={reports}>
          {(data) =>
            data.length === 0 ? (
              <Text c="dimmed" px="md" pb="md">
                Brak bezpośrednich podwładnych.
              </Text>
            ) : (
              <EmployeeTable employees={data} />
            )
          }
        </QueryState>
      </Card>
    </>
  )
}
