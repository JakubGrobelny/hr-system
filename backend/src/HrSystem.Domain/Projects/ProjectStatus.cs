namespace HrSystem.Domain.Projects;

/// <summary>
/// Lifecycle of a project. Stored as the PostgreSQL enum type <c>project_status</c>.
/// <code>
/// Active ──close──▶ Closed ──archive──▶ Archived
///   ▲                 │  ▲                 │
///   └─────reopen──────┘  └─────restore─────┘
/// Active ──archive──▶ Archived (closes it as well)
/// </code>
/// </summary>
public enum ProjectStatus
{
    /// <summary>Work is in progress; members can register time.</summary>
    Active,

    /// <summary>Work has ended; no new time entries. Can be reopened.</summary>
    Closed,

    /// <summary>Closed and put away: read-only, hidden from everyday lists, its name can be reused.</summary>
    Archived,
}
