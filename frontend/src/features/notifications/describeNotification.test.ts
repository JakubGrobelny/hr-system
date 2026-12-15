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
    absenceRequest: null,
    deputyAssignment: null,
  }
}

function absenceNotification(type: NotificationType, actor = manager): AppNotification {
  return {
    ...notification(type, actor),
    timesheet: null,
    absenceRequest: { id: 'a1', type: 'AnnualLeave', startDate: '2027-02-08', endDate: '2027-02-12', employee },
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

  it('sends the approver to the absence request', () => {
    const requested = describeNotification(absenceNotification('AbsenceRequested', employee))
    const cancelled = describeNotification(absenceNotification('AbsenceCancelled', employee))

    expect(requested).toEqual({
      title: 'Wniosek o nieobecność do rozpatrzenia',
      message: 'Jan Wiśniewski · Urlop wypoczynkowy 8–12.02.2027',
      link: '/approvals/absences/a1',
    })
    expect(cancelled.title).toBe('Nieobecność wycofana')
    expect(cancelled.link).toBe('/approvals/absences/a1')
  })

  it('sends the employee to the year of the decided absence', () => {
    const approved = describeNotification(absenceNotification('AbsenceApproved'))
    const rejected = describeNotification(absenceNotification('AbsenceRejected'))

    expect(approved).toEqual({
      title: 'Wniosek o nieobecność zatwierdzony',
      message: 'Urlop wypoczynkowy 8–12.02.2027 · Piotr Nowak',
      link: '/absences?year=2027',
    })
    expect(rejected.title).toContain('odrzucony')
  })

  it('names the manager and the deputy, and leads to the approvals page', () => {
    const deputy = { id: 'd1', name: 'Anna Kowalska' }
    const assignment = { id: 'x1', principal: manager, deputy, startDate: '2026-12-21', endDate: '2026-12-31' }
    const assigned = describeNotification({ ...notification('DeputyAssigned'), timesheet: null, deputyAssignment: assignment })
    const revoked = describeNotification({ ...notification('DeputyRevoked'), timesheet: null, deputyAssignment: assignment })

    expect(assigned).toEqual({
      title: 'Wyznaczono zastępstwo',
      message: 'Przełożony: Piotr Nowak · zastępca: Anna Kowalska · 21–31.12.2026',
      link: '/approvals',
    })
    expect(revoked.title).toBe('Odwołano zastępstwo')
  })

  it('falls back to a generic text when the record is missing', () => {
    expect(describeNotification({ ...notification('AbsenceApproved'), absenceRequest: null })).toEqual({
      title: 'Powiadomienie',
      message: 'Piotr Nowak',
      link: '/',
    })
  })
})
