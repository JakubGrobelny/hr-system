namespace HrSystem.Domain.Absences;

/// <summary>Kind of absence. Stored as the PostgreSQL enum type <c>absence_type</c>.</summary>
public enum AbsenceType
{
    /// <summary>Urlop wypoczynkowy: uses the annual leave (art. 152 of the Labour Code).</summary>
    AnnualLeave,

    /// <summary>
    /// Urlop na żądanie: annual leave the employee asks for at the latest on its first day, up to
    /// 4 days a year (art. 167²). It uses the annual leave too.
    /// </summary>
    OnDemandLeave,

    /// <summary>Opieka nad dzieckiem: up to 2 days a year for the care of a child under 14 (art. 188).</summary>
    ChildCareLeave,

    /// <summary>Urlop okolicznościowy: for a wedding, a birth or a funeral in the family.</summary>
    OccasionalLeave,

    /// <summary>Urlop bezpłatny (art. 174).</summary>
    UnpaidLeave,

    /// <summary>Zwolnienie lekarskie: sick leave.</summary>
    SickLeave,
}
