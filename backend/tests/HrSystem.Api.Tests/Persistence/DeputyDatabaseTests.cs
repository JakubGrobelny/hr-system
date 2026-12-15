using HrSystem.Api.Tests.Infrastructure;
using HrSystem.Domain.Approvals;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HrSystem.Api.Tests.Persistence;

// Inside the namespace, so they take precedence over the API response records with the same names.
using DeputyAssignment = HrSystem.Domain.Approvals.DeputyAssignment;
using Employee = HrSystem.Domain.Employees.Employee;

/// <summary>
/// Rules of deputy assignments enforced by PostgreSQL: a principal has one deputy at a time, nobody
/// stands in for themselves, and an assignment is only ever revoked, once, never changed or deleted.
/// </summary>
public sealed class DeputyDatabaseTests(HrSystemApiFactory factory) : IClassFixture<HrSystemApiFactory>
{
    [Fact]
    public async Task OverlappingAssignmentsOfAPrincipal_AreRejected_ButRevokedOnesFreeTheirDays()
    {
        var people = await AddPeopleAsync();
        var first = Assignment(people, Day(2023, 3, 6), Day(2023, 3, 10));
        await AddAsync(first);

        var error = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.ExclusionViolation, () =>
            AddAsync(new DeputyAssignment(people.PrincipalId, people.OtherId, Day(2023, 3, 10), Day(2023, 3, 12), people.PrincipalId, DateTimeOffset.UtcNow)));
        await RevokeAsync(first.Id, people.PrincipalId);
        await AddAsync(new DeputyAssignment(people.PrincipalId, people.OtherId, Day(2023, 3, 10), Day(2023, 3, 12), people.PrincipalId, DateTimeOffset.UtcNow));
        // Another principal may have the same deputy at the same time.
        await AddAsync(new DeputyAssignment(people.OtherId, people.DeputyId, Day(2023, 3, 6), Day(2023, 3, 10), people.OtherId, DateTimeOffset.UtcNow));

        Assert.Equal("ex_deputy_assignments_no_overlap", error.ConstraintName);
    }

    [Fact]
    public async Task Assignment_WithAnInvalidPeriodDeputyOrRevocation_IsRejected()
    {
        var people = await AddPeopleAsync();
        var assignment = Assignment(people, Day(2023, 4, 3), Day(2023, 4, 7));
        await AddAsync(assignment);

        var self = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            InsertAsync(people.PrincipalId, people.PrincipalId, Day(2023, 5, 1), Day(2023, 5, 2), people.PrincipalId));
        var endsBeforeStart = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            InsertAsync(people.PrincipalId, people.DeputyId, Day(2023, 5, 2), Day(2023, 5, 1), people.PrincipalId));
        var revokedByNobody = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsync($"UPDATE deputy_assignments SET revoked_at = now() WHERE id = {assignment.Id}"));

        Assert.Equal("ck_deputy_assignments_not_self", self.ConstraintName);
        Assert.Equal("ck_deputy_assignments_period", endsBeforeStart.ConstraintName);
        Assert.Equal("ck_deputy_assignments_revocation", revokedByNobody.ConstraintName);
    }

    [Fact]
    public async Task Assignment_CanOnlyBeRevokedOnce_NeverChangedOrDeleted()
    {
        var people = await AddPeopleAsync();
        var assignment = Assignment(people, Day(2023, 6, 5), Day(2023, 6, 9));
        await AddAsync(assignment);

        var extended = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsync($"UPDATE deputy_assignments SET end_date = end_date + 7 WHERE id = {assignment.Id}"));
        var revokedAndShortened = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE deputy_assignments SET revoked_at = now(), revoked_by_id = {people.PrincipalId}, end_date = start_date WHERE id = {assignment.Id}"));
        await RevokeAsync(assignment.Id, people.PrincipalId);
        var restored = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE deputy_assignments SET revoked_at = NULL, revoked_by_id = NULL WHERE id = {assignment.Id}"));
        var revokedAgain = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"UPDATE deputy_assignments SET revoked_at = now() + interval '1 day' WHERE id = {assignment.Id}"));
        var deleted = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsOwnerAsync($"DELETE FROM deputy_assignments WHERE id = {assignment.Id}"));
        // CASCADE, because notifications reference the table; the trigger stops it before anything is emptied.
        var truncated = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () =>
            ExecuteSqlAsOwnerAsync($"TRUNCATE deputy_assignments CASCADE"));

        Assert.All(
            [extended, revokedAndShortened, restored, revokedAgain, deleted, truncated],
            error => Assert.Equal("ck_deputy_assignments_fixed", error.ConstraintName));
        Assert.True(await factory.ExecuteDbContextAsync(db => db.DeputyAssignments.AnyAsync(d => d.Id == assignment.Id)));
    }

    [Fact]
    public async Task DeputyNotification_MustReferenceItsAssignment()
    {
        var people = await AddPeopleAsync();
        var assignment = Assignment(people, Day(2023, 9, 4), Day(2023, 9, 8));
        await AddAsync(assignment);

        var withoutAssignment = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"""
             INSERT INTO notifications (id, recipient_id, type, actor_id, created_at)
             VALUES ({Guid.CreateVersion7()}, {people.DeputyId}, 'deputy_assigned', {people.PrincipalId}, now())
             """));
        var absenceTypeWithAssignment = await DatabaseAssert.RejectsAsync(PostgresErrorCodes.CheckViolation, () => ExecuteSqlAsync(
            $"""
             INSERT INTO notifications (id, recipient_id, type, actor_id, deputy_assignment_id, created_at)
             VALUES ({Guid.CreateVersion7()}, {people.DeputyId}, 'absence_requested', {people.PrincipalId}, {assignment.Id}, now())
             """));
        await ExecuteSqlAsync(
            $"""
             INSERT INTO notifications (id, recipient_id, type, actor_id, deputy_assignment_id, created_at)
             VALUES ({Guid.CreateVersion7()}, {people.DeputyId}, 'deputy_assigned', {people.PrincipalId}, {assignment.Id}, now())
             """);

        Assert.All([withoutAssignment, absenceTypeWithAssignment], error => Assert.Equal("ck_notifications_subject", error.ConstraintName));
    }

    private static DateOnly Day(int year, int month, int day) => new(year, month, day);

    private sealed record People(Guid PrincipalId, Guid DeputyId, Guid OtherId);

    private static DeputyAssignment Assignment(People people, DateOnly startDate, DateOnly endDate) =>
        new(people.PrincipalId, people.DeputyId, startDate, endDate, people.PrincipalId, DateTimeOffset.UtcNow);

    /// <summary>A new principal, a deputy and another employee, hired in 2020.</summary>
    private async Task<People> AddPeopleAsync()
    {
        var principal = new Employee("Test", "Kierownik", $"{Guid.NewGuid():N}@hr.local", new DateOnly(2020, 1, 1));
        var deputy = new Employee("Test", "Zastępca", $"{Guid.NewGuid():N}@hr.local", new DateOnly(2020, 1, 1));
        var other = new Employee("Test", "Pracownik", $"{Guid.NewGuid():N}@hr.local", new DateOnly(2020, 1, 1));
        await factory.ExecuteDbContextAsync(db =>
        {
            db.AddRange(principal, deputy, other);
            return db.SaveChangesAsync();
        });

        return new People(principal.Id, deputy.Id, other.Id);
    }

    private Task InsertAsync(Guid principalId, Guid deputyId, DateOnly startDate, DateOnly endDate, Guid createdById) =>
        ExecuteSqlAsync(
            $"""
             INSERT INTO deputy_assignments (id, principal_id, deputy_id, start_date, end_date, created_by_id, created_at)
             VALUES ({Guid.CreateVersion7()}, {principalId}, {deputyId}, {startDate}, {endDate}, {createdById}, now())
             """);

    private Task RevokeAsync(Guid assignmentId, Guid revokedById) =>
        factory.ExecuteDbContextAsync(async db =>
        {
            var assignment = await db.DeputyAssignments.SingleAsync(d => d.Id == assignmentId);
            // The domain refuses to revoke an assignment that has ended; the database does not care.
            typeof(DeputyAssignment).GetProperty(nameof(DeputyAssignment.RevokedAt))!.SetValue(assignment, DateTimeOffset.UtcNow);
            typeof(DeputyAssignment).GetProperty(nameof(DeputyAssignment.RevokedById))!.SetValue(assignment, revokedById);
            await db.SaveChangesAsync();
        });

    private Task ExecuteSqlAsync(FormattableString sql) =>
        factory.ExecuteDbContextAsync(db => db.Database.ExecuteSqlAsync(sql));

    // For changes the application's role has no privilege for (DatabaseRolesTests): the trigger
    // stops them even for the owner.
    private Task ExecuteSqlAsOwnerAsync(FormattableString sql) =>
        factory.ExecuteAsOwnerAsync(db => db.Database.ExecuteSqlAsync(sql));

    private Task AddAsync(object entity) =>
        factory.ExecuteDbContextAsync(db =>
        {
            db.Add(entity);
            return db.SaveChangesAsync();
        });
}
