import {
  AppShell,
  Avatar,
  Badge,
  Burger,
  Group,
  Menu,
  NavLink,
  ScrollArea,
  Text,
  Title,
  UnstyledButton,
} from '@mantine/core'
import { useDisclosure } from '@mantine/hooks'
import { notifications } from '@mantine/notifications'
import { IconChevronDown, IconLogout } from '@tabler/icons-react'
import { Link, Outlet, useLocation, useNavigate } from 'react-router'
import { getErrorMessage } from '../api/client'
import { useAuth } from '../auth/AuthContext'
import { roleLabel } from '../auth/roles'
import { pendingTotal, useApprovalSummary } from '../features/approvals/api'
import { NotificationBell } from '../features/notifications/NotificationBell'
import type { LoginLocationState } from '../pages/LoginPage'
import { visibleNavigation, type ModuleKey } from './navigation'

export function AppLayout() {
  const [navbarOpened, { toggle: toggleNavbar, close: closeNavbar }] = useDisclosure()
  const { user, logout } = useAuth()
  const location = useLocation()
  const navigate = useNavigate()
  const approvals = useApprovalSummary()

  if (!user) return null

  const sections = visibleNavigation({ roles: user.roles, isApprover: approvals.data?.isApprover ?? false })
  /** Counts of things waiting for the user, shown next to the menu items. */
  const counts: Partial<Record<ModuleKey, number>> = { approvals: pendingTotal(approvals.data) }
  const isActive = (path: string) =>
    path === '/' ? location.pathname === '/' : location.pathname === path || location.pathname.startsWith(`${path}/`)

  const handleLogout = async () => {
    try {
      await logout()
    } catch (error) {
      // The tab is signed out anyway; only the server may still keep the session.
      notifications.show({ color: 'red', title: 'Wylogowanie nie powiodło się', message: getErrorMessage(error) })
    }
    // No `from`: whoever signs in next starts on the dashboard, not on this user's last page.
    navigate('/login', { replace: true, state: { signedOut: true } satisfies LoginLocationState })
  }

  return (
    <AppShell
      header={{ height: 56 }}
      navbar={{ width: 270, breakpoint: 'sm', collapsed: { mobile: !navbarOpened } }}
      padding="lg"
    >
      <AppShell.Header>
        <Group h="100%" px="md" justify="space-between">
          <Group gap="sm">
            <Burger opened={navbarOpened} onClick={toggleNavbar} hiddenFrom="sm" size="sm" aria-label="Menu" />
            <UnstyledButton component={Link} to="/">
              <Title order={4}>HR System</Title>
            </UnstyledButton>
          </Group>

          <Group gap="sm">
            <NotificationBell />
            <Menu position="bottom-end" withinPortal>
              <Menu.Target>
                <UnstyledButton aria-label="Menu użytkownika">
                  <Group gap="xs">
                    <Avatar color="blue" radius="xl" size="sm">
                      {user.firstName[0]}
                      {user.lastName[0]}
                    </Avatar>
                    <Text size="sm" fw={500} visibleFrom="xs">
                      {user.firstName} {user.lastName}
                    </Text>
                    <IconChevronDown size={14} />
                  </Group>
                </UnstyledButton>
              </Menu.Target>
              <Menu.Dropdown>
                <Menu.Label>{user.email}</Menu.Label>
                <Menu.Label>{user.roles.map(roleLabel).join(', ')}</Menu.Label>
                <Menu.Divider />
                <Menu.Item leftSection={<IconLogout size={16} />} onClick={handleLogout}>
                  Wyloguj
                </Menu.Item>
              </Menu.Dropdown>
            </Menu>
          </Group>
        </Group>
      </AppShell.Header>

      <AppShell.Navbar p="sm">
        <ScrollArea>
          <nav aria-label="Menu główne">
            {sections.map((section) => (
              <div key={section.label}>
                <Text size="xs" fw={700} c="dimmed" tt="uppercase" px="sm" mt="md" mb={4}>
                  {section.label}
                </Text>
                {section.items.map((item) => (
                  <NavLink
                    key={item.key}
                    component={Link}
                    to={item.path}
                    label={item.label}
                    leftSection={<item.icon size={18} stroke={1.6} />}
                    rightSection={
                      counts[item.key] ? (
                        <Badge size="sm" circle aria-label={`Oczekujące: ${counts[item.key]}`}>
                          {counts[item.key]}
                        </Badge>
                      ) : undefined
                    }
                    active={isActive(item.path)}
                    onClick={closeNavbar}
                  />
                ))}
              </div>
            ))}
          </nav>
        </ScrollArea>
      </AppShell.Navbar>

      <AppShell.Main>
        <Outlet />
      </AppShell.Main>
    </AppShell>
  )
}
