using HrSystem.Application.Abstractions;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Notifications;

/// <summary>
/// In-app notifications of the signed-in user. Other services add notifications with
/// <see cref="NotifyAboutTimesheet"/>, <see cref="NotifyAboutAbsenceRequest"/> and
/// <see cref="NotifyAboutDeputyAssignment"/>, so they are saved together with the change they report.
/// </summary>
public sealed class NotificationService(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
{
    /// <summary>How many of the newest notifications the list shows.</summary>
    public const int ListLimit = 30;

    public async Task<NotificationListDto> GetAsync(CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();

        var items = await db.Notifications
            .AsNoTracking()
            .Where(n => n.RecipientId == me)
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Take(ListLimit)
            .Select(n => new NotificationDto(
                n.Id,
                n.Type,
                n.CreatedAt,
                n.ReadAt != null,
                new EntityRef(n.Actor!.Id, n.Actor.FirstName + " " + n.Actor.LastName),
                n.Timesheet == null
                    ? null
                    : new NotificationTimesheetDto(
                        n.Timesheet.Id,
                        n.Timesheet.WeekStart,
                        new EntityRef(n.Timesheet.Employee!.Id, n.Timesheet.Employee.FirstName + " " + n.Timesheet.Employee.LastName)),
                n.AbsenceRequest == null
                    ? null
                    : new NotificationAbsenceRequestDto(
                        n.AbsenceRequest.Id,
                        n.AbsenceRequest.Type,
                        n.AbsenceRequest.StartDate,
                        n.AbsenceRequest.EndDate,
                        new EntityRef(n.AbsenceRequest.Employee!.Id, n.AbsenceRequest.Employee.FirstName + " " + n.AbsenceRequest.Employee.LastName)),
                n.DeputyAssignment == null
                    ? null
                    : new NotificationDeputyAssignmentDto(
                        n.DeputyAssignment.Id,
                        new EntityRef(n.DeputyAssignment.Principal!.Id, n.DeputyAssignment.Principal.FirstName + " " + n.DeputyAssignment.Principal.LastName),
                        new EntityRef(n.DeputyAssignment.Deputy!.Id, n.DeputyAssignment.Deputy.FirstName + " " + n.DeputyAssignment.Deputy.LastName),
                        n.DeputyAssignment.StartDate,
                        n.DeputyAssignment.EndDate)))
            .ToListAsync(cancellationToken);

        var unreadCount = await db.Notifications.CountAsync(n => n.RecipientId == me && n.ReadAt == null, cancellationToken);

        return new NotificationListDto(items, unreadCount);
    }

    public async Task MarkReadAsync(Guid id, CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        var notification = await db.Notifications.FirstOrDefaultAsync(n => n.Id == id && n.RecipientId == me, cancellationToken)
                           ?? throw new NotFoundException(nameof(Notification), id);

        notification.MarkRead(timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkAllReadAsync(CancellationToken cancellationToken)
    {
        var me = CurrentEmployeeId();
        var now = timeProvider.GetUtcNow();

        await db.Notifications
            .Where(n => n.RecipientId == me && n.ReadAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(n => n.ReadAt, now), cancellationToken);
    }

    /// <summary>
    /// Adds a notification about a timesheet for each recipient. Nothing is saved here: the caller
    /// saves the notifications together with the timesheet change.
    /// </summary>
    public void NotifyAboutTimesheet(IEnumerable<Guid> recipientIds, NotificationType type, Guid actorId, Guid timesheetId)
    {
        var now = timeProvider.GetUtcNow();
        foreach (var recipientId in recipientIds.Distinct())
        {
            db.Notifications.Add(Notification.AboutTimesheet(recipientId, type, actorId, timesheetId, now));
        }
    }

    /// <summary>
    /// Adds a notification about an absence request for each recipient. Nothing is saved here: the
    /// caller saves the notifications together with the request.
    /// </summary>
    public void NotifyAboutAbsenceRequest(IEnumerable<Guid> recipientIds, NotificationType type, Guid actorId, Guid absenceRequestId)
    {
        var now = timeProvider.GetUtcNow();
        foreach (var recipientId in recipientIds.Distinct())
        {
            db.Notifications.Add(Notification.AboutAbsenceRequest(recipientId, type, actorId, absenceRequestId, now));
        }
    }

    /// <summary>
    /// Adds a notification about a deputy assignment for each recipient. Nothing is saved here: the
    /// caller saves the notifications together with the assignment.
    /// </summary>
    public void NotifyAboutDeputyAssignment(IEnumerable<Guid> recipientIds, NotificationType type, Guid actorId, Guid deputyAssignmentId)
    {
        var now = timeProvider.GetUtcNow();
        foreach (var recipientId in recipientIds.Distinct())
        {
            db.Notifications.Add(Notification.AboutDeputyAssignment(recipientId, type, actorId, deputyAssignmentId, now));
        }
    }

    private Guid CurrentEmployeeId() =>
        currentUser.EmployeeId ?? throw new ForbiddenAccessException("The signed-in user is not linked to an employee profile.");
}
