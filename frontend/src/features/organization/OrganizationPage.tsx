import { Stack, Tabs, Title } from '@mantine/core'
import { IconSitemap, IconUsers, IconUsersGroup } from '@tabler/icons-react'
import { useSearchParams } from 'react-router'
import { EmployeeDirectory } from './EmployeeDirectory'
import { OrgChart } from './OrgChart'
import { TeamList } from './TeamList'

const tabs = ['employees', 'chart', 'teams'] as const
type Tab = (typeof tabs)[number]

function isTab(value: string | null): value is Tab {
  return tabs.includes(value as Tab)
}

export function OrganizationPage() {
  const [params, setParams] = useSearchParams()
  const tabParam = params.get('tab')
  const tab: Tab = isTab(tabParam) ? tabParam : 'employees'

  // Switching tabs drops the directory filters; the employees tab is the default (no parameter).
  const showTab = (value: string | null) => setParams(value && value !== 'employees' ? { tab: value } : {})

  return (
    <Stack>
      <Title order={2}>Struktura organizacyjna</Title>
      <Tabs value={tab} onChange={showTab} keepMounted={false}>
        <Tabs.List>
          <Tabs.Tab value="employees" leftSection={<IconUsers size={16} />}>
            Pracownicy
          </Tabs.Tab>
          <Tabs.Tab value="chart" leftSection={<IconSitemap size={16} />}>
            Schemat
          </Tabs.Tab>
          <Tabs.Tab value="teams" leftSection={<IconUsersGroup size={16} />}>
            Zespoły
          </Tabs.Tab>
        </Tabs.List>

        <Tabs.Panel value="employees" pt="md">
          <EmployeeDirectory />
        </Tabs.Panel>
        <Tabs.Panel value="chart" pt="md">
          <OrgChart />
        </Tabs.Panel>
        <Tabs.Panel value="teams" pt="md">
          <TeamList />
        </Tabs.Panel>
      </Tabs>
    </Stack>
  )
}
