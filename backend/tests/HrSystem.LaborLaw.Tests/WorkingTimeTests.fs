[<FsCheck.Xunit.Properties(Arbitrary = [| typeof<HrSystem.LaborLaw.Tests.Generators> |])>]
module HrSystem.LaborLaw.Tests.WorkingTimeTests

open System
open Xunit
open FsCheck
open FsCheck.Xunit
open HrSystem.LaborLaw

let private countWhere predicate (holidays: PublicHoliday seq) =
    holidays |> Seq.filter (fun holiday -> predicate holiday.Date.DayOfWeek) |> Seq.length

// Published norms: December 2025 was the first one with Wigilia free; in August 2026 the 15th falls
// on a Saturday, which lowers the norm although no weekday is free.
[<Theory>]
[<InlineData(2025, 12, 20, 160)>]
[<InlineData(2026, 8, 21, 160)>]
[<InlineData(2026, 11, 20, 160)>]
[<InlineData(2026, 12, 21, 160)>]
[<InlineData(2026, 2, 20, 160)>]
let ``Month norms`` (year: int, month: int, workingDays: int, hours: int) =
    let norm = WorkingTime.MonthNorm(year, month)

    equal workingDays norm.WorkingDays
    equal hours norm.Hours

[<Fact>]
let ``The norm of 2026 is 2008 hours`` () =
    let norm = WorkingTime.Norm(DateOnly(2026, 1, 1), DateOnly(2026, 12, 31))

    equal 2008 norm.Hours
    equal 253 norm.WorkingDays
    equal 14 norm.Holidays.Count

[<Fact>]
let ``A period cannot end before it starts`` () =
    Assert.Throws<ArgumentException>(fun () -> WorkingTime.Norm(DateOnly(2026, 1, 2), DateOnly(2026, 1, 1)) |> ignore)
    |> ignore

[<Property>]
let ``The norm of a period is the sum of the norms of its parts`` (Period(first, last)) (NonNegativeInt split) =
    let middle = first.AddDays(split % (last.DayNumber - first.DayNumber + 1))
    let whole = WorkingTime.Norm(first, last)

    if middle = last then
        true
    else
        let head = WorkingTime.Norm(first, middle)
        let tail = WorkingTime.Norm(middle.AddDays 1, last)
        whole.Hours = head.Hours + tail.Hours && whole.WorkingDays = head.WorkingDays + tail.WorkingDays

[<Property>]
let ``A week has 40 hours less 8 for each holiday not on a Sunday`` (Period(first, _)) =
    let norm = WorkingTime.Norm(first, first.AddDays 6)
    norm.Hours = 40 - 8 * countWhere (fun day -> day <> DayOfWeek.Sunday) norm.Holidays

[<Property>]
let ``Only holidays on a Saturday make the norm lower than the working days`` (Period(first, last)) =
    let norm = WorkingTime.Norm(first, last)
    norm.Hours = WorkingTime.HoursPerDay * (norm.WorkingDays - countWhere ((=) DayOfWeek.Saturday) norm.Holidays)

[<Property>]
let ``Working days are the days the calendar calls working days`` (Period(first, last)) =
    let workingDays =
        seq { first.DayNumber .. last.DayNumber }
        |> Seq.filter (DateOnly.FromDayNumber >> PolishCalendar.IsWorkingDay)
        |> Seq.length

    WorkingTime.Norm(first, last).WorkingDays = workingDays
