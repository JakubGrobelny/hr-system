import { Card, Group, Select, Text, TextInput } from '@mantine/core'
import { useDebouncedValue } from '@mantine/hooks'
import { IconSearch } from '@tabler/icons-react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { QueryState } from '../../pages/QueryState'
import { employeeKeys, employeesApi, type EmployeeSearch } from '../employees/api'
import { organizationApi, organizationKeys } from './api'
import { EmployeeTable } from './EmployeeTable'

type FilterName = 'teamId' | 'positionId'

/** Employee search. Team and position filters live in the URL, so they can be linked to. */
export function EmployeeDirectory() {
  const [params, setParams] = useSearchParams()
  const [search, setSearch] = useState('')
  const [debouncedSearch] = useDebouncedValue(search.trim(), 300)

  const filters: EmployeeSearch = {
    search: debouncedSearch,
    teamId: params.get('teamId'),
    positionId: params.get('positionId'),
  }

  const employees = useQuery({
    queryKey: employeeKeys.search(filters),
    queryFn: () => employeesApi.search(filters),
    placeholderData: keepPreviousData,
  })
  const teams = useQuery({ queryKey: organizationKeys.teams, queryFn: organizationApi.getTeams })
  const positions = useQuery({ queryKey: organizationKeys.positions, queryFn: organizationApi.getPositions })

  const setFilter = (name: FilterName, value: string | null) =>
    setParams(
      (current) => {
        const next = new URLSearchParams(current)
        if (value) next.set(name, value)
        else next.delete(name)
        return next
      },
      { replace: true },
    )

  return (
    <>
      <Group grow align="flex-end" mb="md" preventGrowOverflow={false}>
        <TextInput
          label="Szukaj"
          placeholder="Imię, nazwisko lub e-mail"
          leftSection={<IconSearch size={16} />}
          value={search}
          onChange={(event) => setSearch(event.currentTarget.value)}
        />
        <Select
          label="Zespół"
          placeholder="Wszystkie zespoły"
          data={teams.data?.map((team) => ({ value: team.id, label: team.name })) ?? []}
          value={filters.teamId ?? null}
          onChange={(value) => setFilter('teamId', value)}
          searchable
          clearable
        />
        <Select
          label="Stanowisko"
          placeholder="Wszystkie stanowiska"
          data={positions.data?.map((position) => ({ value: position.id, label: position.name })) ?? []}
          value={filters.positionId ?? null}
          onChange={(value) => setFilter('positionId', value)}
          searchable
          clearable
        />
      </Group>

      <Card withBorder radius="md" p={0}>
        <QueryState query={employees}>
          {(data) =>
            data.length === 0 ? (
              <Text c="dimmed" p="md">
                Brak pracowników spełniających kryteria wyszukiwania.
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
