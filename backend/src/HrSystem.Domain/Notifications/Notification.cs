using HrSystem.Domain.Absences;
using HrSystem.Domain.Approvals;
using HrSystem.Domain.Common;
using HrSystem.Domain.Employees;
using HrSystem.Domain.TimeTracking;

namespace HrSystem.Domain.Notifications;

/// <summary>
/// An in-app notification about an event that needs the recipient's attention. It references
/// the record it is about (<see cref="TimesheetId"/>, <see cref="AbsenceRequestId"/> or
/// <see cref="DeputyAssignmentId"/>); the client builds the message and the link from it.
/// </summary>
public sealed class Notification : Entity
{
    // Required by EF Core.
    private Notification()
    {
    }

    private Notification(Guid recipientId, NotificationType type, Guid actorId, DateTimeOffset createdAt)
    {
        RecipientId = recipientId;
        Type = type;
        ActorId = actorId;
        CreatedAt = createdAt;
    }

    public Guid RecipientId { get; private init; }

    public Employee? Recipient { get; private init; }

    public NotificationType Type { get; private init; }

    /// <summary>The employee whose action caused the notification.</summary>
    public Guid ActorId { get; private init; }

    public Employee? Actor { get; private init; }

    public Guid? TimesheetId { get; private init; }

    public Timesheet? Timesheet { get; private init; }

    public Guid? AbsenceRequestId { get; private init; }

    public AbsenceRequest? AbsenceRequest { get; private init; }

    public Guid? DeputyAssignmentId { get; private init; }

    public DeputyAssignment? DeputyAssignment { get; private init; }

    public DateTimeOffset CreatedAt { get; private init; }

    /// <summary>When the recipient read the notification; null while it is unread.</summary>
    public DateTimeOffset? ReadAt { get; private set; }

    public bool IsRead => ReadAt is not null;

    public static Notification AboutTimesheet(
        Guid recipientId, NotificationType type, Guid actorId, Guid timesheetId, DateTimeOffset createdAt)
    {
        if (type is not (NotificationType.TimesheetSubmitted or NotificationType.TimesheetApproved or NotificationType.TimesheetRejected))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "Not a timesheet notification.");
        }

        return new Notification(recipientId, type, actorId, createdAt) { TimesheetId = timesheetId };
    }

    public static Notification AboutAbsenceRequest(
        Guid recipientId, NotificationType type, Guid actorId, Guid absenceRequestId, DateTimeOffset createdAt)
    {
        if (type is not (NotificationType.AbsenceRequested or NotificationType.AbsenceApproved
            or NotificationType.AbsenceRejected or NotificationType.AbsenceCancelled))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "Not an absence notification.");
        }

        return new Notification(recipientId, type, actorId, createdAt) { AbsenceRequestId = absenceRequestId };
    }

    public static Notification AboutDeputyAssignment(
        Guid recipientId, NotificationType type, Guid actorId, Guid deputyAssignmentId, DateTimeOffset createdAt)
    {
        if (type is not (NotificationType.DeputyAssigned or NotificationType.DeputyRevoked))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "Not a deputy notification.");
        }

        return new Notification(recipientId, type, actorId, createdAt) { DeputyAssignmentId = deputyAssignmentId };
    }

    public void MarkRead(DateTimeOffset readAt) => ReadAt ??= readAt;
}
