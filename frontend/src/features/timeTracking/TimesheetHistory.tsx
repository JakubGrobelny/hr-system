import { Text, Timeline } from '@mantine/core'
import { IconCheck, IconSend, IconX } from '@tabler/icons-react'
import { formatTimestamp } from '../../format'
import type { TimesheetHistoryEntry, TimesheetStatus } from './api'
import { timesheetHistoryLabels, timesheetStatusColors } from './timesheetStatus'

const icons: Record<TimesheetStatus, typeof IconSend> = {
  Submitted: IconSend,
  Approved: IconCheck,
  Rejected: IconX,
}

/** Status changes of a timesheet, oldest first. */
export function TimesheetHistory({ history }: { history: readonly TimesheetHistoryEntry[] }) {
  if (history.length === 0) {
    return (
      <Text size="sm" c="dimmed">
        Timesheet nie został jeszcze wysłany.
      </Text>
    )
  }

  return (
    <Timeline active={history.length - 1} bulletSize={22} lineWidth={2}>
      {history.map((change, index) => {
        const Icon = icons[change.status]
        return (
          <Timeline.Item
            key={index}
            color={timesheetStatusColors[change.status]}
            bullet={<Icon size={12} />}
            title={timesheetHistoryLabels[change.status]}
          >
            <Text size="xs" c="dimmed">
              {change.changedBy.name} · {formatTimestamp(change.changedAt)}
            </Text>
            {change.comment && (
              <Text size="sm" mt={4} style={{ whiteSpace: 'pre-wrap' }}>
                {change.comment}
              </Text>
            )}
          </Timeline.Item>
        )
      })}
    </Timeline>
  )
}
