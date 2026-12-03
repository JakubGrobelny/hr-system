import { Stack, Tabs, Title } from '@mantine/core'
import { IconBriefcase, IconUsers, IconUsersGroup } from '@tabler/icons-react'
import { EmployeesPanel } from './EmployeesPanel'
import { PositionsPanel } from './PositionsPanel'
import { TeamsPanel } from './TeamsPanel'

/** HR data: employee records, teams and positions. Employment history and salaries come later. */
export function HrPage() {
  return (
    <Stack>
      <Title order={2}>Dane kadrowe</Title>
      <Tabs defaultValue="employees" keepMounted={false}>
        <Tabs.List>
          <Tabs.Tab value="employees" leftSection={<IconUsers size={16} />}>
            Pracownicy
          </Tabs.Tab>
          <Tabs.Tab value="teams" leftSection={<IconUsersGroup size={16} />}>
            Zespoły
          </Tabs.Tab>
          <Tabs.Tab value="positions" leftSection={<IconBriefcase size={16} />}>
            Stanowiska
          </Tabs.Tab>
        </Tabs.List>

        <Tabs.Panel value="employees" pt="md">
          <EmployeesPanel />
        </Tabs.Panel>
        <Tabs.Panel value="teams" pt="md">
          <TeamsPanel />
        </Tabs.Panel>
        <Tabs.Panel value="positions" pt="md">
          <PositionsPanel />
        </Tabs.Panel>
      </Tabs>
    </Stack>
  )
}
