import { describe, expect, it } from 'vitest'
import type { AppNotification, NotificationType } from './api'
import { describeNotification } from './describeNotification'

const employee = { id: 'e1', name: 'Jan Wiśniewski' }
const manager = { id: 'm1', name: 'Piotr Nowak' }

function notification(type: NotificationType, actor = manager): AppNotification {
  return {
    id: 'n1',
    type,
    createdAt: '2026-12-07T09:00:00+00:00',
    isRead: false,
    actor,
    timesheet: { id: 't1', weekStart: '2026-11-30', employee },
  }
}

describe('describeNotification', () => {
  it('sends the approver to the timesheet waiting for their decision', () => {
    expect(describeNotification(notification('TimesheetSubmitted', employee))).toEqual({
      title: 'Timesheet do zatwierdzenia',
      message: 'Jan Wiśniewski · Tydzień 30.11–6.12.2026',
      link: '/approvals/timesheets/t1',
    })
  })

  it('sends the employee to the decided week', () => {
    const approved = describeNotification(notification('TimesheetApproved'))
    const rejected = describeNotification(notification('TimesheetRejected'))

    expect(approved.link).toBe('/time-tracking?week=2026-11-30')
    expect(approved.message).toBe('Tydzień 30.11–6.12.2026 · Piotr Nowak')
    expect(rejected.title).toContain('odrzucony')
    expect(rejected.link).toBe('/time-tracking?week=2026-11-30')
  })
})
