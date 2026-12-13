using HrSystem.Application.TimeTracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HrSystem.Infrastructure.Persistence.Configurations;

/// <summary>Maps the view <c>weekly_work_time</c>, created in SQL by the AddTimesheets migration.</summary>
internal sealed class WeeklyWorkTimeConfiguration : IEntityTypeConfiguration<WeeklyWorkTime>
{
    public void Configure(EntityTypeBuilder<WeeklyWorkTime> builder)
    {
        builder.HasNoKey();
        builder.ToView("weekly_work_time");
    }
}
