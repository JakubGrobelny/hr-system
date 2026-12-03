import { Stack, Tabs, Title } from '@mantine/core'
import { IconBriefcase, IconBuildingStore } from '@tabler/icons-react'
import { useAuth } from '../../auth/AuthContext'
import { Roles } from '../../auth/roles'
import { ClientsPanel } from './ClientsPanel'
import { ProjectList } from './ProjectList'

export function ProjectsPage() {
  const { hasAnyRole } = useAuth()

  return (
    <Stack>
      <Title order={2}>Projekty</Title>
      {hasAnyRole(Roles.Manager) ? (
        <Tabs defaultValue="projects" keepMounted={false}>
          <Tabs.List>
            <Tabs.Tab value="projects" leftSection={<IconBriefcase size={16} />}>
              Projekty
            </Tabs.Tab>
            <Tabs.Tab value="clients" leftSection={<IconBuildingStore size={16} />}>
              Klienci
            </Tabs.Tab>
          </Tabs.List>
          <Tabs.Panel value="projects" pt="md">
            <ProjectList />
          </Tabs.Panel>
          <Tabs.Panel value="clients" pt="md">
            <ClientsPanel />
          </Tabs.Panel>
        </Tabs>
      ) : (
        <ProjectList />
      )}
    </Stack>
  )
}
