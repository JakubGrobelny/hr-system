namespace HrSystem.LaborLaw

open System
open System.Collections.Generic

/// The working time norm (wymiar czasu pracy) of a full-time employee in a period.
type WorkingTimeNorm =
    {
        /// The first day of the period.
        Start: DateOnly
        /// The last day of the period, included.
        End: DateOnly
        /// The public holidays in the period, including those on a Sunday.
        Holidays: IReadOnlyList<PublicHoliday>
        /// Days from Monday to Friday that are not public holidays.
        WorkingDays: int
        /// The norm in hours (art. 130 of the Labour Code): 8 hours for each day from Monday to
        /// Friday, less 8 hours for each public holiday that does not fall on a Sunday. A holiday on a
        /// Saturday lowers the norm too, so it can be lower than 8 × WorkingDays: the employer gives
        /// another day off instead.
        Hours: int
    }

module internal Norms =

    [<Literal>]
    let HoursPerDay = 8

    let compute (first: DateOnly) (last: DateOnly) : WorkingTimeNorm =
        if last < first then
            invalidArg (nameof last) "The period ends before it starts."

        let holidays = Holidays.between first last
        let holidayDays = holidays |> List.map _.Date |> set

        // 40 hours for each full week plus 8 for each remaining Monday to Friday (art. 130 §1) is the
        // same as 8 for every Monday to Friday, since any 7 consecutive days contain five of them.
        let weekdays =
            seq { first.DayNumber .. last.DayNumber }
            |> Seq.map DateOnly.FromDayNumber
            |> Seq.filter (Holidays.isWeekend >> not)
            |> Seq.length

        let weekdayHolidays = holidayDays |> Set.filter (Holidays.isWeekend >> not) |> Set.count

        // Art. 130 §2: each holiday falling on a day other than Sunday lowers the norm by 8 hours.
        let loweringHolidays =
            holidayDays |> Set.filter (fun day -> day.DayOfWeek <> DayOfWeek.Sunday) |> Set.count

        { Start = first
          End = last
          Holidays = Holidays.readOnly holidays
          WorkingDays = weekdays - weekdayHolidays
          Hours = HoursPerDay * (weekdays - loweringHolidays) }

/// The working time norm of full-time employees.
[<AbstractClass; Sealed>]
type WorkingTime =

    /// The daily norm of a full-time employee (art. 129 §1 of the Labour Code).
    static member HoursPerDay = Norms.HoursPerDay

    /// The norm from `first` to `last`, both included.
    static member Norm(first: DateOnly, last: DateOnly) : WorkingTimeNorm = Norms.compute first last

    /// The norm of a calendar month.
    static member MonthNorm(year: int, month: int) : WorkingTimeNorm =
        let first = DateOnly(year, month, 1)
        Norms.compute first (first.AddMonths(1).AddDays(-1))
