using HrSystem.Application.Abstractions;
using HrSystem.Application.TimeTracking;
using HrSystem.Domain.Absences;
using HrSystem.Domain.Approvals;
using HrSystem.Domain.Common;
using HrSystem.Domain.Employees;
using HrSystem.Domain.Notifications;
using HrSystem.Domain.Organization;
using HrSystem.Domain.Projects;
using HrSystem.Domain.SettlementPeriods;
using HrSystem.Domain.TimeTracking;
using HrSystem.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, TimeProvider timeProvider)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options), IAppDbContext
{
    /// <summary>
    /// ICU collation that compares text case-insensitively ("Backend" = "backend"). Columns using
    /// it get case-insensitive equality and unique indexes. PostgreSQL 17 does not support LIKE on
    /// such columns, so it is only used for names that are not searched with LIKE.
    /// </summary>
    public const string CaseInsensitiveCollation = "case_insensitive";

    public DbSet<Employee> Employees => Set<Employee>();

    public DbSet<Team> Teams => Set<Team>();

    public DbSet<Position> Positions => Set<Position>();

    public DbSet<Client> Clients => Set<Client>();

    public DbSet<Project> Projects => Set<Project>();

    public DbSet<TimeEntry> TimeEntries => Set<TimeEntry>();

    public DbSet<Timesheet> Timesheets => Set<Timesheet>();

    public DbSet<TimesheetHistoryEntry> TimesheetHistory => Set<TimesheetHistoryEntry>();

    public DbSet<WeeklyWorkTime> WeeklyWorkTimes => Set<WeeklyWorkTime>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<ClosedPeriod> ClosedPeriods => Set<ClosedPeriod>();

    public DbSet<AbsenceRequest> AbsenceRequests => Set<AbsenceRequest>();

    public DbSet<LeaveAdjustment> LeaveAdjustments => Set<LeaveAdjustment>();

    public DbSet<DeputyAssignment> DeputyAssignments => Set<DeputyAssignment>();

    /// <inheritdoc />
    /// <remarks>The advisory lock's key comes from <c>leave_balance_lock_key</c> (AddAbsences migration).</remarks>
    public Task LockLeaveBalanceAsync(Guid employeeId, int year, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(leave_balance_lock_key({employeeId}, {year}))", cancellationToken);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyAuditTimestamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyAuditTimestamps();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasCollation(CaseInsensitiveCollation, locale: "und-u-ks-level2", provider: "icu", deterministic: false);

        // Lets GiST indexes compare plain values (uuid with =), needed by exclusion constraints
        // that combine an id with a time range.
        builder.HasPostgresExtension("btree_gist");

        // Shorter, schema-friendly names for the ASP.NET Core Identity tables.
        builder.Entity<ApplicationUser>().ToTable("users");
        builder.Entity<IdentityRole<Guid>>().ToTable("roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");

        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    private void ApplyAuditTimestamps()
    {
        var now = timeProvider.GetUtcNow();

        foreach (var entry in ChangeTracker.Entries<IAuditableEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = now;
                    break;
                case EntityState.Modified:
                    entry.Entity.UpdatedAt = now;
                    break;
            }
        }
    }
}
