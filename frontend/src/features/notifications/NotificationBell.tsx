import {
  ActionIcon,
  Box,
  Button,
  Divider,
  Group,
  Indicator,
  Popover,
  ScrollArea,
  Text,
  ThemeIcon,
  UnstyledButton,
} from '@mantine/core'
import {
  IconArrowBackUp,
  IconBeach,
  IconBell,
  IconCalendarCheck,
  IconCalendarX,
  IconCircleCheck,
  IconCircleX,
  IconClockHour4,
  IconUserShare,
  IconUserX,
  type TablerIcon,
} from '@tabler/icons-react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router'
import { formatTimestamp } from '../../format'
import { QueryState } from '../../pages/QueryState'
import { absenceKeys } from '../absences/api'
import { approvalKeys } from '../approvals/api'
import { deputyKeys } from '../deputies/api'
import { timeTrackingKeys } from '../timeTracking/api'
import { notificationKeys, notificationsApi, type AppNotification, type NotificationType } from './api'
import { describeNotification } from './describeNotification'

const typeStyles: Record<NotificationType, { icon: TablerIcon; color: string }> = {
  TimesheetSubmitted: { icon: IconClockHour4, color: 'blue' },
  TimesheetApproved: { icon: IconCircleCheck, color: 'green' },
  TimesheetRejected: { icon: IconCircleX, color: 'red' },
  AbsenceRequested: { icon: IconBeach, color: 'blue' },
  AbsenceApproved: { icon: IconCalendarCheck, color: 'green' },
  AbsenceRejected: { icon: IconCalendarX, color: 'red' },
  AbsenceCancelled: { icon: IconArrowBackUp, color: 'gray' },
  DeputyAssigned: { icon: IconUserShare, color: 'blue' },
  DeputyRevoked: { icon: IconUserX, color: 'gray' },
}

/** The bell in the header: unread count and the newest notifications, which lead to their records. */
export function NotificationBell() {
  const [opened, setOpened] = useState(false)
  const navigate = useNavigate()
  const queryClient = useQueryClient()

  // Notifications are caused by other people, so the list is polled.
  const list = useQuery({ queryKey: notificationKeys.all, queryFn: notificationsApi.get, refetchInterval: 30_000 })
  const refresh = () => queryClient.invalidateQueries({ queryKey: notificationKeys.all })
  const markRead = useMutation({ mutationFn: notificationsApi.markRead, onSettled: refresh })
  const markAllRead = useMutation({ mutationFn: notificationsApi.markAllRead, onSettled: refresh })

  const unread = list.data?.unreadCount ?? 0

  // A new notification means someone else changed a record the user may be looking at, e.g. decided
  // on their timesheet: refresh what it can be about. Null: loaded, no notifications yet.
  const newestId = list.data ? (list.data.items[0]?.id ?? null) : undefined
  const seenNewestId = useRef<string | null | undefined>(undefined)
  useEffect(() => {
    if (newestId === undefined) return
    if (seenNewestId.current !== undefined && seenNewestId.current !== newestId) {
      void queryClient.invalidateQueries({ queryKey: timeTrackingKeys.all })
      void queryClient.invalidateQueries({ queryKey: absenceKeys.all })
      void queryClient.invalidateQueries({ queryKey: approvalKeys.all })
      void queryClient.invalidateQueries({ queryKey: deputyKeys.all })
    }
    seenNewestId.current = newestId
  }, [newestId, queryClient])

  const open = (notification: AppNotification) => {
    setOpened(false)
    if (!notification.isRead) markRead.mutate(notification.id)
    navigate(describeNotification(notification).link)
  }

  return (
    <Popover opened={opened} onChange={setOpened} position="bottom-end" width={380} shadow="md" withinPortal>
      <Popover.Target>
        <Indicator label={unread > 99 ? '99+' : unread} size={16} offset={6} color="red" disabled={unread === 0}>
          <ActionIcon
            variant="subtle"
            color="gray"
            size="lg"
            aria-label={unread > 0 ? `Powiadomienia (nieprzeczytane: ${unread})` : 'Powiadomienia'}
            onClick={() => setOpened((current) => !current)}
          >
            <IconBell size={20} />
          </ActionIcon>
        </Indicator>
      </Popover.Target>
      <Popover.Dropdown p={0}>
        <Group justify="space-between" px="md" py="xs">
          <Text fw={600}>Powiadomienia</Text>
          {unread > 0 && (
            <Button variant="subtle" size="compact-xs" loading={markAllRead.isPending} onClick={() => markAllRead.mutate()}>
              Oznacz wszystkie jako przeczytane
            </Button>
          )}
        </Group>
        <Divider />
        <ScrollArea.Autosize mah={440}>
          <QueryState query={list}>
            {(data) =>
              data.items.length === 0 ? (
                <Text size="sm" c="dimmed" p="md">
                  Brak powiadomień.
                </Text>
              ) : (
                data.items.map((notification) => (
                  <NotificationItem key={notification.id} notification={notification} onOpen={open} />
                ))
              )
            }
          </QueryState>
        </ScrollArea.Autosize>
      </Popover.Dropdown>
    </Popover>
  )
}

function NotificationItem({
  notification,
  onOpen,
}: {
  notification: AppNotification
  onOpen: (notification: AppNotification) => void
}) {
  const { title, message } = describeNotification(notification)
  const { icon: Icon, color } = typeStyles[notification.type]

  return (
    <UnstyledButton
      display="block"
      w="100%"
      px="md"
      py="sm"
      bg={notification.isRead ? undefined : 'var(--mantine-color-blue-light)'}
      onClick={() => onOpen(notification)}
    >
      <Group wrap="nowrap" align="flex-start" gap="sm">
        <ThemeIcon variant="light" color={color} radius="xl">
          <Icon size={16} />
        </ThemeIcon>
        <Box style={{ minWidth: 0 }}>
          <Text size="sm" fw={notification.isRead ? 400 : 600}>
            {title}
          </Text>
          <Text size="sm">{message}</Text>
          <Text size="xs" c="dimmed">
            {formatTimestamp(notification.createdAt)}
          </Text>
        </Box>
      </Group>
    </UnstyledButton>
  )
}
