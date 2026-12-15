import { Stack, Tabs, Title } from '@mantine/core'
import { IconBeach, IconBriefcase, IconUserShare, IconUsers, IconUsersGroup } from '@tabler/icons-react'
import { DeputiesPanel } from './DeputiesPanel'
import { EmployeesPanel } from './EmployeesPanel'
import { LeavePanel } from './LeavePanel'
import { PositionsPanel } from './PositionsPanel'
import { TeamsPanel } from './TeamsPanel'

/** HR data: employee records, teams, positions, leave and deputies. Employment history and salaries come later. */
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
          <Tabs.Tab value="leave" leftSection={<IconBeach size={16} />}>
            Urlopy
          </Tabs.Tab>
          <Tabs.Tab value="deputies" leftSection={<IconUserShare size={16} />}>
            Zastępstwa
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
        <Tabs.Panel value="leave" pt="md">
          <LeavePanel />
        </Tabs.Panel>
        <Tabs.Panel value="deputies" pt="md">
          <DeputiesPanel />
        </Tabs.Panel>
      </Tabs>
    </Stack>
  )
}
