namespace HrSystem.Domain.Approvals;

/// <summary>Where a deputy assignment stands on a day; computed, not stored.</summary>
public enum DeputyAssignmentStatus
{
    /// <summary>Starts later.</summary>
    Upcoming,

    /// <summary>The deputy stands in for the principal today.</summary>
    Active,

    /// <summary>Its last day has passed.</summary>
    Ended,

    /// <summary>Revoked before it ended.</summary>
    Revoked,
}
