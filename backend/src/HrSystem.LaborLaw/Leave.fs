namespace HrSystem.LaborLaw

open System

/// How an employee's annual leave for a year was determined.
type LeaveEntitlementBasis =
    /// Employed for the whole year: the full annual entitlement.
    | Full = 0
    /// The employment starts or ends during the year (art. 155¹ of the Labour Code): 1/12 of the annual
    /// entitlement for each calendar month of employment, an incomplete month counted as a full one.
    | Prorated = 1
    /// The year the employee started their first job (art. 153 §1): 1/12 of the annual entitlement
    /// after each completed month of work.
    | Accruing = 2
    /// Not employed in the year.
    | NotEmployed = 3

/// The employment data the annual leave entitlement depends on.
type LeaveEmployment =
    {
        /// The first day of employment.
        HireDate: DateOnly
        /// The last day of employment; null while it lasts.
        EndDate: Nullable<DateOnly>
        /// Months of earlier work and of education (art. 155 §1: up to 8 years for a university degree)
        /// that count towards seniority, as of the hire date.
        PriorSeniorityMonths: int
        /// Whether this is the employee's first job (art. 153 §1): then leave accrues monthly in the
        /// year they were hired.
        IsFirstJob: bool
        /// The part of full time the employee works; the leave is proportional to it (art. 154 §2).
        WorkingTime: WorkingTimeFraction
    }

/// An employee's annual leave for a calendar year, as of a day.
type LeaveEntitlement =
    {
        Year: int
        /// The annual entitlement for the employee's seniority (art. 154 §1): 20 days, or 26 days once
        /// seniority reaches 10 years.
        AnnualDays: int
        /// The days of leave the employee is entitled to in the year, as of the day it was computed for.
        /// For part-time work, proportionally to the working time fraction, rounded up (art. 154 §2).
        Days: int
        /// The same in minutes, 8 hours a day (art. 154² §2). Leave is used by the hours of the days off
        /// (art. 154² §1), so a part-time employee working shorter days gets as many days off as a
        /// full-time one.
        Minutes: int
        Basis: LeaveEntitlementBasis
        /// The months the days were computed from: calendar months of employment in the year (Prorated),
        /// completed months of work (Accruing), 12 (Full) or 0 (NotEmployed).
        Months: int
        /// The day seniority reaches 10 years. From then on, the employee is entitled to 26 days a year,
        /// already in the year it happens (art. 158).
        HigherEntitlementFrom: DateOnly
    }

module internal Entitlement =

    [<Literal>]
    let StandardDays = 20

    [<Literal>]
    let HigherDays = 26

    [<Literal>]
    let HigherAfterMonths = 120

    [<Literal>]
    let OnDemandDaysPerYear = 4

    [<Literal>]
    let ChildCareDaysPerYear = 2

    let private validate (employment: LeaveEmployment) =
        if employment.PriorSeniorityMonths < 0 then
            invalidArg (nameof employment.PriorSeniorityMonths) "Prior seniority cannot be negative."

        if employment.EndDate.HasValue && employment.EndDate.Value < employment.HireDate then
            invalidArg (nameof employment.EndDate) "The employment ends before it starts."

        Fraction.ensureValid employment.WorkingTime

    /// The last day of the `months`-th month counted from `start` (art. 112 of the Civil Code): the day
    /// before the day with the start's number, or the last day of the month if it has no such day.
    let private endOfMonths (start: DateOnly) (months: int) =
        let corresponding = start.AddMonths months
        if corresponding.Day < start.Day then corresponding else corresponding.AddDays -1

    /// Months of work completed from `start` by the end of `day`.
    let completedMonths (start: DateOnly) (day: DateOnly) =
        let rec count months =
            if endOfMonths start (months + 1) <= day then count (months + 1) else months

        if day < start then 0 else count 0

    /// Calendar months from `first` to `last`, also those included only partly.
    let calendarMonths (first: DateOnly) (last: DateOnly) =
        (last.Year - first.Year) * 12 + last.Month - first.Month + 1

    let higherEntitlementFrom (employment: LeaveEmployment) =
        let missing = HigherAfterMonths - employment.PriorSeniorityMonths
        if missing <= 0 then employment.HireDate else (endOfMonths employment.HireDate missing).AddDays 1

    /// 1/12 of the annual entitlement per month, times the working time fraction. An incomplete day of
    /// leave is rounded up (art. 154 §2, art. 155¹ §3), once, after both proportions are applied.
    let private proportional annualDays months (fraction: WorkingTimeFraction) =
        let numerator = annualDays * months * fraction.Numerator
        let denominator = 12 * fraction.Denominator
        (numerator + denominator - 1) / denominator

    let compute (employment: LeaveEmployment) (year: int) (asOf: DateOnly) : LeaveEntitlement =
        validate employment
        Holidays.ensureSupported year

        let yearStart = DateOnly(year, 1, 1)
        let yearEnd = DateOnly(year, 12, 31)
        let day = if asOf < yearStart then yearStart elif asOf > yearEnd then yearEnd else asOf

        let employedFrom = max employment.HireDate yearStart
        let employedUntil = if employment.EndDate.HasValue then min employment.EndDate.Value yearEnd else yearEnd
        let higherFrom = higherEntitlementFrom employment

        let entitlement annualDays months basis =
            let days = proportional annualDays months employment.WorkingTime

            { Year = year
              AnnualDays = annualDays
              Days = days
              Minutes = days * WorkingTimeFraction.MinutesPerFullDay
              Basis = basis
              Months = months
              HigherEntitlementFrom = higherFrom }

        if employedUntil < employedFrom then
            entitlement StandardDays 0 LeaveEntitlementBasis.NotEmployed
        else
            // Seniority is taken on the day, kept within the employment: reaching 10 years while
            // employed raises the whole year's entitlement (art. 158), and before the hire date the
            // employee is treated as hired.
            let seniorityDay = max employedFrom (min day employedUntil)
            let annualDays = if higherFrom <= seniorityDay then HigherDays else StandardDays

            if employment.IsFirstJob && year = employment.HireDate.Year then
                entitlement annualDays (completedMonths employment.HireDate (min day employedUntil)) LeaveEntitlementBasis.Accruing
            elif employedFrom > yearStart || employedUntil < yearEnd then
                entitlement annualDays (calendarMonths employedFrom employedUntil) LeaveEntitlementBasis.Prorated
            else
                entitlement annualDays 12 LeaveEntitlementBasis.Full

/// Leave under the Polish Labour Code, for an employee working from Monday to Friday, the same hours
/// every day: 8 hours times their working time fraction.
[<AbstractClass; Sealed>]
type Leave =

    /// The annual leave of an employee with less than 10 years of seniority (art. 154 §1).
    static member StandardAnnualDays = Entitlement.StandardDays

    /// The annual leave of an employee with at least 10 years of seniority (art. 154 §1).
    static member HigherAnnualDays = Entitlement.HigherDays

    /// Days of annual leave an employee can take on demand in a calendar year (art. 167²).
    static member OnDemandDaysPerYear = Entitlement.OnDemandDaysPerYear

    /// Days off for the care of a child under 14 in a calendar year (art. 188 §1).
    static member ChildCareDaysPerYear = Entitlement.ChildCareDaysPerYear

    /// The employee's annual leave for `year`, as of `asOf`: what they had acquired by that day. A day
    /// outside the year counts as its first or last day.
    static member AnnualEntitlement(employment: LeaveEmployment, year: int, asOf: DateOnly) : LeaveEntitlement =
        Entitlement.compute employment year asOf

    /// The days of leave a period takes (art. 154² §1): its working days, from Monday to Friday
    /// without public holidays.
    static member WorkingDays(first: DateOnly, last: DateOnly) : int =
        if last < first then
            invalidArg (nameof last) "The period ends before it starts."

        seq { first.DayNumber .. last.DayNumber }
        |> Seq.filter (DateOnly.FromDayNumber >> PolishCalendar.IsWorkingDay)
        |> Seq.length

    /// The minutes of leave a period takes from an employee working `fraction` of full time
    /// (art. 154² §1): the hours they would have worked on its working days.
    static member Minutes(first: DateOnly, last: DateOnly, fraction: WorkingTimeFraction) : int =
        Fraction.ensureValid fraction
        Leave.WorkingDays(first, last) * fraction.DailyMinutes
