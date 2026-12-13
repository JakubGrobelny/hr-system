[<FsCheck.Xunit.Properties(Arbitrary = [| typeof<HrSystem.LaborLaw.Tests.Generators> |])>]
module HrSystem.LaborLaw.Tests.PolishCalendarTests

open System
open FsCheck.Xunit
open HrSystem.LaborLaw
open Xunit

let private date (text: string) = DateOnly.Parse text

let private holidayDates (year: int) =
    PolishCalendar.PublicHolidays year |> Seq.map _.Date |> List.ofSeq

[<Theory>]
[<InlineData(2008, "2008-03-23")>]
[<InlineData(2011, "2011-04-24")>]
[<InlineData(2024, "2024-03-31")>]
[<InlineData(2025, "2025-04-20")>]
[<InlineData(2026, "2026-04-05")>]
[<InlineData(2038, "2038-04-25")>]
let ``Easter Sunday falls on the known dates`` (year: int, expected: string) =
    equal (date expected) (PolishCalendar.EasterSunday year)

[<Fact>]
let ``The holidays of 2026`` () =
    equal
        [ date "2026-01-01" // Nowy Rok
          date "2026-01-06" // Trzech Króli
          date "2026-04-05" // Wielkanoc
          date "2026-04-06" // Poniedziałek Wielkanocny
          date "2026-05-01"
          date "2026-05-03"
          date "2026-05-24" // Zielone Świątki
          date "2026-06-04" // Boże Ciało
          date "2026-08-15"
          date "2026-11-01"
          date "2026-11-11"
          date "2026-12-24"
          date "2026-12-25"
          date "2026-12-26" ]
        (holidayDates 2026)

[<Fact>]
let ``Holidays follow the law of their year`` () =
    // Święto Trzech Króli since 2011, Wigilia since 2025.
    Assert.DoesNotContain(date "2010-01-06", holidayDates 2010)
    Assert.Contains(date "2011-01-06", holidayDates 2011)
    Assert.DoesNotContain(date "2024-12-24", holidayDates 2024)
    Assert.Contains(date "2025-12-24", holidayDates 2025)

[<Fact>]
let ``Working days are weekdays that are not holidays`` () =
    Assert.True(PolishCalendar.IsWorkingDay(date "2026-12-23")) // Wednesday
    Assert.False(PolishCalendar.IsWorkingDay(date "2026-12-24")) // Thursday, Wigilia
    Assert.False(PolishCalendar.IsWorkingDay(date "2026-12-19")) // Saturday
    Assert.True(PolishCalendar.IsPublicHoliday(date "2026-08-15")) // a Saturday holiday

[<Fact>]
let ``Years before 1990 are not supported`` () =
    Assert.Throws<ArgumentOutOfRangeException>(fun () -> PolishCalendar.PublicHolidays 1989 |> ignore) |> ignore
    Assert.Throws<ArgumentOutOfRangeException>(fun () -> PolishCalendar.EasterSunday 1989 |> ignore) |> ignore

[<Property>]
let ``Easter Sunday is a Sunday between 22 March and 25 April`` (Year year) =
    let easter = PolishCalendar.EasterSunday year
    easter.DayOfWeek = DayOfWeek.Sunday && DateOnly(year, 3, 22) <= easter && easter <= DateOnly(year, 4, 25)

[<Property>]
let ``Movable holidays fall on their days of the week`` (Year year) =
    let dayOfWeek name =
        (PolishCalendar.PublicHolidays year |> Seq.find (fun holiday -> holiday.Name = name)).Date.DayOfWeek

    dayOfWeek "Poniedziałek Wielkanocny" = DayOfWeek.Monday
    && dayOfWeek "Zielone Świątki" = DayOfWeek.Sunday
    && dayOfWeek "Boże Ciało" = DayOfWeek.Thursday

[<Property>]
let ``A year has distinct holidays in calendar order, as many as the law of that year lists`` (Year year) =
    let expected = if year >= 2025 then 14 elif year >= 2011 then 13 else 12
    let dates = holidayDates year

    dates.Length = expected
    && dates = List.sort dates
    && List.distinct dates = dates
    && dates |> List.forall (fun day -> day.Year = year)

[<Property>]
let ``The holidays of a range are those of its years that fall within it`` (Period(first, last)) =
    let expected =
        [ first.Year .. last.Year ]
        |> List.collect holidayDates
        |> List.filter (fun day -> first <= day && day <= last)

    let actual = PolishCalendar.PublicHolidays(first, last) |> Seq.map _.Date |> List.ofSeq
    actual = expected
