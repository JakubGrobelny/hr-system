namespace HrSystem.LaborLaw

open System
open System.Collections.Generic

/// A public holiday: a day free from work under the act of 18 January 1951 on days free from work
/// (ustawa o dniach wolnych od pracy).
type PublicHoliday = { Date: DateOnly; Name: string }

module internal Holidays =

    /// The earliest year with today's set of holidays, apart from later additions: the act of
    /// 6 April 1990 restored 3 May and abolished 22 July.
    [<Literal>]
    let MinYear = 1990

    type private Rule =
        | Fixed of month: int * day: int
        | DaysAfterEaster of days: int

    type private Definition = { Name: string; Rule: Rule; Since: int }

    let private definitions =
        [ { Name = "Nowy Rok"; Rule = Fixed(1, 1); Since = MinYear }
          { Name = "Święto Trzech Króli"; Rule = Fixed(1, 6); Since = 2011 }
          { Name = "Wielkanoc"; Rule = DaysAfterEaster 0; Since = MinYear }
          { Name = "Poniedziałek Wielkanocny"; Rule = DaysAfterEaster 1; Since = MinYear }
          { Name = "Święto Pracy"; Rule = Fixed(5, 1); Since = MinYear }
          { Name = "Święto Konstytucji 3 Maja"; Rule = Fixed(5, 3); Since = MinYear }
          { Name = "Zielone Świątki"; Rule = DaysAfterEaster 49; Since = MinYear }
          { Name = "Boże Ciało"; Rule = DaysAfterEaster 60; Since = MinYear }
          { Name = "Wniebowzięcie Najświętszej Maryi Panny"; Rule = Fixed(8, 15); Since = MinYear }
          { Name = "Wszystkich Świętych"; Rule = Fixed(11, 1); Since = MinYear }
          { Name = "Narodowe Święto Niepodległości"; Rule = Fixed(11, 11); Since = MinYear }
          { Name = "Wigilia Bożego Narodzenia"; Rule = Fixed(12, 24); Since = 2025 }
          { Name = "Boże Narodzenie"; Rule = Fixed(12, 25); Since = MinYear }
          { Name = "Drugi dzień Bożego Narodzenia"; Rule = Fixed(12, 26); Since = MinYear } ]

    let ensureSupported (year: int) =
        if year < MinYear || year > DateOnly.MaxValue.Year then
            raise (ArgumentOutOfRangeException(nameof year, year, $"Public holidays are known for the years {MinYear}–9999."))

    /// The holidays of the year, in calendar order.
    let inYear (year: int) : PublicHoliday list =
        ensureSupported year
        let easter = Easter.sunday year

        definitions
        |> List.filter (fun definition -> definition.Since <= year)
        |> List.map (fun definition ->
            let date =
                match definition.Rule with
                | Fixed(month, day) -> DateOnly(year, month, day)
                | DaysAfterEaster days -> easter.AddDays days

            { PublicHoliday.Date = date; Name = definition.Name })
        |> List.sortBy _.Date

    /// The holidays from `first` to `last`, both included, in calendar order.
    let between (first: DateOnly) (last: DateOnly) : PublicHoliday list =
        [ first.Year .. last.Year ]
        |> List.collect inYear
        |> List.filter (fun holiday -> first <= holiday.Date && holiday.Date <= last)

    let isHoliday (day: DateOnly) =
        inYear day.Year |> List.exists (fun holiday -> holiday.Date = day)

    let isWeekend (day: DateOnly) =
        day.DayOfWeek = DayOfWeek.Saturday || day.DayOfWeek = DayOfWeek.Sunday

    let readOnly (items: 'T list) : IReadOnlyList<'T> = System.Array.AsReadOnly(List.toArray items)

/// Polish public holidays and working days, for the years 1990–9999.
[<AbstractClass; Sealed>]
type PolishCalendar =

    /// The earliest supported year.
    static member MinYear = Holidays.MinYear

    /// Easter Sunday of the year; the movable holidays are counted from it.
    static member EasterSunday(year: int) : DateOnly =
        Holidays.ensureSupported year
        Easter.sunday year

    /// The public holidays of the year, in calendar order.
    static member PublicHolidays(year: int) : IReadOnlyList<PublicHoliday> =
        Holidays.inYear year |> Holidays.readOnly

    /// The public holidays from `first` to `last`, both included, in calendar order.
    static member PublicHolidays(first: DateOnly, last: DateOnly) : IReadOnlyList<PublicHoliday> =
        if last < first then
            invalidArg (nameof last) "The range ends before it starts."

        Holidays.between first last |> Holidays.readOnly

    static member IsPublicHoliday(day: DateOnly) : bool = Holidays.isHoliday day

    /// A day from Monday to Friday that is not a public holiday.
    static member IsWorkingDay(day: DateOnly) : bool =
        not (Holidays.isWeekend day) && not (Holidays.isHoliday day)
