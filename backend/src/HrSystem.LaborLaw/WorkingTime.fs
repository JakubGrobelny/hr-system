namespace HrSystem.LaborLaw

open System
open System.Collections.Generic

/// The part of full time an employee works (wymiar czasu pracy, "etat"), e.g. 1/2 or 3/4. The
/// employee's norms and annual leave are proportional to it (art. 129 §1, art. 154 §2).
type WorkingTimeFraction =
    { Numerator: int
      Denominator: int }

    /// Full time, 1/1.
    static member Full = { Numerator = 1; Denominator = 1 }

    /// The minutes of a full-time working day (art. 129 §1: 8 hours); also the minutes of a day of
    /// leave (art. 154² §2).
    static member MinutesPerFullDay = 480

    /// The largest denominator accepted, e.g. 15/16.
    static member MaxDenominator = 16

    /// Whether it is a fraction from 1/16 to 1/1 whose daily norm is a whole number of minutes, so that
    /// every norm and day of leave computed from it is one too (e.g. 1/7 is not).
    member this.IsValid =
        this.Denominator >= 1
        && this.Denominator <= WorkingTimeFraction.MaxDenominator
        && this.Numerator >= 1
        && this.Numerator <= this.Denominator
        && WorkingTimeFraction.MinutesPerFullDay * this.Numerator % this.Denominator = 0

    /// The daily norm in minutes: 8 hours times the fraction.
    member this.DailyMinutes = WorkingTimeFraction.MinutesPerFullDay * this.Numerator / this.Denominator

    override this.ToString() = $"{this.Numerator}/{this.Denominator}"

module internal Fraction =

    let ensureValid (fraction: WorkingTimeFraction) =
        if not fraction.IsValid then
            invalidArg (nameof fraction) $"{fraction} is not a supported working time fraction."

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

/// The working time norm of full-time employees, and of part-time ones in proportion.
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

    /// The norm in minutes of an employee working `fraction` of full time: the full-time norm times
    /// the fraction. It is a whole number of minutes, as the full-time norm is a multiple of 8 hours.
    static member NormMinutes(norm: WorkingTimeNorm, fraction: WorkingTimeFraction) : int =
        Fraction.ensureValid fraction
        norm.Hours * 60 * fraction.Numerator / fraction.Denominator
