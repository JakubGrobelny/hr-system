using HrSystem.Application.Abstractions;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Notifications;

/// <summary>
/// In-app notifications of the signed-in user. Other services add notifications with
/// <see cref="NotifyAboutTimesheet"/>, so they are saved together with the change they report.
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
                        new EntityRef(n.Timesheet.Employee!.Id, n.Timesheet.Employee.FirstName + " " + n.Timesheet.Employee.LastName))))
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

    private Guid CurrentEmployeeId() =>
        currentUser.EmployeeId ?? throw new ForbiddenAccessException("The signed-in user is not linked to an employee profile.");
}
