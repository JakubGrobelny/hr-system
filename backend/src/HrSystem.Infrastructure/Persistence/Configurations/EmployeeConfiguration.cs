using HrSystem.Domain.Employees;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HrSystem.Infrastructure.Persistence.Configurations;

internal sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.FirstName).HasMaxLength(Employee.NameMaxLength).IsRequired();
        builder.Property(e => e.LastName).HasMaxLength(Employee.NameMaxLength).IsRequired();
        builder.Property(e => e.Email).HasMaxLength(Employee.EmailMaxLength).IsRequired();

        builder.HasIndex(e => e.Email).IsUnique();
        builder.HasIndex(e => new { e.LastName, e.FirstName });

        // Teams and positions cannot be deleted while employees (also former ones) reference them.
        builder.HasOne(e => e.Team)
            .WithMany()
            .HasForeignKey(e => e.TeamId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Position)
            .WithMany()
            .HasForeignKey(e => e.PositionId)
            .OnDelete(DeleteBehavior.Restrict);

        // Cycles in the reporting chain are rejected by the trigger
        // trg_employees_manager_hierarchy (see the AddOrganizationStructure migration).
        builder.HasOne(e => e.Manager)
            .WithMany()
            .HasForeignKey(e => e.ManagerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_employees_manager_not_self", "manager_id <> id");
            t.HasCheckConstraint(
                "ck_employees_employment_period",
                "employment_end_date IS NULL OR employment_end_date >= hire_date");
            t.HasCheckConstraint(
                "ck_employees_prior_seniority",
                $"prior_seniority_months BETWEEN 0 AND {Employee.MaxPriorSeniorityMonths}");

            // A fraction of full time whose working day is a whole number of minutes.
            t.HasCheckConstraint(
                "ck_employees_working_time",
                $"""
                working_time_denominator BETWEEN 1 AND {Employee.MaxWorkingTimeDenominator}
                AND working_time_numerator BETWEEN 1 AND working_time_denominator
                AND {Employee.MinutesPerFullDay} * working_time_numerator % working_time_denominator = 0
                """);
        });

        builder.Ignore(e => e.FullName);
        builder.Ignore(e => e.DailyMinutes);
    }
}
