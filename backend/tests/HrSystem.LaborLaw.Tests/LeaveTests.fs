[<FsCheck.Xunit.Properties(Arbitrary = [| typeof<HrSystem.LaborLaw.Tests.Generators> |])>]
module HrSystem.LaborLaw.Tests.LeaveTests

open System
open Xunit
open FsCheck
open FsCheck.Xunit
open HrSystem.LaborLaw

let private employment (hireDate: DateOnly) (endDate: DateOnly option) (priorMonths: int) (isFirstJob: bool) =
    { HireDate = hireDate
      EndDate = Option.toNullable endDate
      PriorSeniorityMonths = priorMonths
      IsFirstJob = isFirstJob
      WorkingTime = WorkingTimeFraction.Full }

let private fraction numerator denominator : WorkingTimeFraction =
    { Numerator = numerator; Denominator = denominator }

let private partTime numerator denominator (employment: LeaveEmployment) =
    { employment with WorkingTime = fraction numerator denominator }

let private entitlement employment year (asOf: DateOnly) = Leave.AnnualEntitlement(employment, year, asOf)

let private lastDayOf (year: int) = DateOnly(year, 12, 31)

/// A year around the employment, from the one before the hire date on.
let private yearNear (Employment employment) (offset: int) = employment.HireDate.Year - 1 + offset % 15

[<Fact>]
let ``A whole year gives 20 days, or 26 after 10 years of seniority`` () =
    let junior = entitlement (employment (DateOnly(2020, 1, 1)) None 0 false) 2026 (DateOnly(2026, 2, 1))
    let senior = entitlement (employment (DateOnly(2020, 1, 1)) None 120 false) 2026 (DateOnly(2026, 2, 1))

    equal (20, 20, LeaveEntitlementBasis.Full, 12) (junior.AnnualDays, junior.Days, junior.Basis, junior.Months)
    equal (26, 26) (senior.AnnualDays, senior.Days)

[<Fact>]
let ``Reaching 10 years during the year raises that year's leave from the day it happens`` () =
    let hiredTenYearsBefore = employment (DateOnly(2016, 7, 1)) None 0 false

    let before = entitlement hiredTenYearsBefore 2026 (DateOnly(2026, 6, 30))
    let after = entitlement hiredTenYearsBefore 2026 (DateOnly(2026, 7, 1))

    equal (DateOnly(2026, 7, 1)) after.HigherEntitlementFrom
    equal 20 before.Days
    equal 26 after.Days

[<Fact>]
let ``Education and earlier work count towards seniority`` () =
    // Eight years of university count as 96 months; two more years of work make ten.
    let graduate = employment (DateOnly(2020, 3, 1)) None 96 false

    equal (DateOnly(2022, 3, 1)) (entitlement graduate 2021 (lastDayOf 2021)).HigherEntitlementFrom
    equal 20 (entitlement graduate 2021 (lastDayOf 2021)).Days
    equal 26 (entitlement graduate 2022 (lastDayOf 2022)).Days

[<Fact>]
let ``Joining during the year gives leave for each calendar month left, rounded up`` () =
    // March to December: 10/12 of 20 days is 16.67, rounded up to 17.
    let hired = entitlement (employment (DateOnly(2026, 3, 15)) None 0 false) 2026 (DateOnly(2026, 3, 15))

    equal (17, LeaveEntitlementBasis.Prorated, 10) (hired.Days, hired.Basis, hired.Months)

[<Fact>]
let ``Leaving during the year gives leave for each calendar month worked`` () =
    // January to June, with June worked only in part: 6/12 of 20 days.
    let leaving = entitlement (employment (DateOnly(2020, 1, 1)) (Some(DateOnly(2026, 6, 10))) 0 false) 2026 (DateOnly(2026, 1, 5))

    equal (10, LeaveEntitlementBasis.Prorated, 6) (leaving.Days, leaving.Basis, leaving.Months)

[<Fact>]
let ``In the first job, leave accrues after each completed month of work`` () =
    let firstJob = employment (DateOnly(2026, 3, 15)) None 0 true
    let on (day: DateOnly) = entitlement firstJob day.Year day

    equal (0, LeaveEntitlementBasis.Accruing) ((on (DateOnly(2026, 4, 13))).Days, (on (DateOnly(2026, 4, 13))).Basis)
    // The first month of work ends on 14 April: 1/12 of 20 days, rounded up.
    equal (2, 1) ((on (DateOnly(2026, 4, 14))).Days, (on (DateOnly(2026, 4, 14))).Months)
    // Nine months end by 14 December; the tenth only in January.
    equal (15, 9) ((on (lastDayOf 2026)).Days, (on (lastDayOf 2026)).Months)
    // From the next year on, the full leave on 1 January (art. 153 §2).
    equal (20, LeaveEntitlementBasis.Full) ((on (DateOnly(2027, 1, 1))).Days, (on (DateOnly(2027, 1, 1))).Basis)

[<Fact>]
let ``A month of work started on the 31st ends on the last day of a shorter month`` () =
    let firstJob = employment (DateOnly(2026, 1, 31)) None 0 true

    equal 0 (entitlement firstJob 2026 (DateOnly(2026, 2, 27))).Months
    equal 1 (entitlement firstJob 2026 (DateOnly(2026, 2, 28))).Months

[<Fact>]
let ``There is no leave in a year without employment`` () =
    let hired = employment (DateOnly(2026, 3, 15)) (Some(DateOnly(2027, 6, 10))) 0 false

    equal (0, LeaveEntitlementBasis.NotEmployed) ((entitlement hired 2025 (lastDayOf 2025)).Days, (entitlement hired 2025 (lastDayOf 2025)).Basis)
    equal 0 (entitlement hired 2028 (lastDayOf 2028)).Days

[<Fact>]
let ``Invalid employment data is rejected`` () =
    let negative = employment (DateOnly(2026, 1, 1)) None -1 false
    let endsBeforeHire = employment (DateOnly(2026, 1, 1)) (Some(DateOnly(2025, 12, 31))) 0 false
    let noWorkingTime = partTime 0 1 (employment (DateOnly(2026, 1, 1)) None 0 false)

    Assert.Throws<ArgumentException>(fun () -> entitlement negative 2026 (lastDayOf 2026) |> ignore) |> ignore
    Assert.Throws<ArgumentException>(fun () -> entitlement endsBeforeHire 2026 (lastDayOf 2026) |> ignore) |> ignore
    Assert.Throws<ArgumentException>(fun () -> entitlement noWorkingTime 2026 (lastDayOf 2026) |> ignore) |> ignore

[<Fact>]
let ``Part-time leave is proportional to the working time, rounded up, and counted at 8 hours a day`` () =
    let hired = employment (DateOnly(2020, 1, 1)) None 0 false
    let senior = employment (DateOnly(2020, 1, 1)) None 120 false
    let on employment = entitlement employment 2026 (DateOnly(2026, 6, 1))

    equal (20, 20 * 480) ((on hired).Days, (on hired).Minutes)
    equal (10, 10 * 480) ((on (partTime 1 2 hired)).Days, (on (partTime 1 2 hired)).Minutes)
    // 3/4 of 26 days is 19.5, rounded up to 20 days of 8 hours: 160 hours.
    equal (20, 160 * 60) ((on (partTime 3 4 senior)).Days, (on (partTime 3 4 senior)).Minutes)
    // 1/8 of 20 days is 2.5, rounded up to 3.
    equal 3 (on (partTime 1 8 hired)).Days

[<Fact>]
let ``Proration by months and by working time is rounded up once, at the end`` () =
    // February to December at 3/4 time: 20 × 11/12 × 3/4 = 13.75 days, so 14. Rounding after each
    // step would give 19 × 3/4 = 14.25, so 15.
    let hired = partTime 3 4 (employment (DateOnly(2026, 2, 2)) None 0 false)

    equal (14, LeaveEntitlementBasis.Prorated, 11) ((entitlement hired 2026 (lastDayOf 2026)).Days, (entitlement hired 2026 (lastDayOf 2026)).Basis, (entitlement hired 2026 (lastDayOf 2026)).Months)

[<Theory>]
[<InlineData(1, 1, true)>]
[<InlineData(1, 2, true)>]
[<InlineData(7, 8, true)>]
[<InlineData(2, 5, true)>]
[<InlineData(1, 16, true)>]
[<InlineData(0, 1, false)>]
[<InlineData(2, 1, false)>]
[<InlineData(1, 7, false)>]
[<InlineData(1, 32, false)>]
[<InlineData(-1, 2, false)>]
let ``Working time fractions are from 1/16 to full time, with a whole number of minutes a day`` (numerator: int, denominator: int, valid: bool) =
    equal valid (fraction numerator denominator).IsValid

[<Fact>]
let ``A day of leave takes the employee's daily hours`` () =
    // 21–31 December 2026: 7 working days.
    let (first, last) = (DateOnly(2026, 12, 21), DateOnly(2026, 12, 31))

    equal (7 * 480) (Leave.Minutes(first, last, WorkingTimeFraction.Full))
    equal (7 * 240) (Leave.Minutes(first, last, fraction 1 2))
    equal (7 * 288) (Leave.Minutes(first, last, fraction 3 5))
    Assert.Throws<ArgumentException>(fun () -> Leave.Minutes(first, last, fraction 1 7) |> ignore) |> ignore

// Christmas 2026: Wigilia (Thursday) and Christmas Day (Friday) are holidays. Easter 2026 is on 5 April.
[<Theory>]
[<InlineData("2026-12-21", "2026-12-31", 7)>]
[<InlineData("2026-03-30", "2026-04-10", 9)>]
[<InlineData("2026-12-26", "2026-12-27", 0)>]
let ``Leave takes the working days of the period`` (first: string, last: string, days: int) =
    equal days (Leave.WorkingDays(DateOnly.Parse first, DateOnly.Parse last))

[<Property>]
let ``The days lie between none and the annual entitlement`` (Employment e as generated) (NonNegativeInt offset) (NonNegativeInt day) =
    let year = yearNear generated offset
    let result = entitlement e year (DateOnly(year, 1, 1).AddDays(day % 365))

    (result.AnnualDays = 20 || result.AnnualDays = 26) && 0 <= result.Days && result.Days <= result.AnnualDays

[<Property>]
let ``The days never decrease as the year goes on`` (Employment e as generated) (NonNegativeInt offset) (NonNegativeInt a) (NonNegativeInt b) =
    let year = yearNear generated offset
    let earlier = DateOnly(year, 1, 1).AddDays(min (a % 365) (b % 365))
    let later = DateOnly(year, 1, 1).AddDays(max (a % 365) (b % 365))

    (entitlement e year earlier).Days <= (entitlement e year later).Days

[<Property>]
let ``A whole year of employment gives the full entitlement`` (Employment e) (PositiveInt offset) =
    let lasting = { e with EndDate = Nullable(); WorkingTime = WorkingTimeFraction.Full }
    let year = e.HireDate.Year + 1 + offset % 10
    let result = entitlement lasting year (DateOnly(year, 6, 30))

    result.Basis = LeaveEntitlementBasis.Full && result.Days = result.AnnualDays

[<Property>]
let ``Seniority of 10 years at the hire date gives 26 days in every year`` (Employment e) (NonNegativeInt offset) =
    let senior = { e with PriorSeniorityMonths = 120 + e.PriorSeniorityMonths; EndDate = Nullable() }
    let year = e.HireDate.Year + offset % 15
    let result = entitlement senior year (lastDayOf year)

    result.AnnualDays = 26

[<Property>]
let ``Accrual in the first job never gives more than proration`` (Employment e) =
    let year = e.HireDate.Year
    let accruing = entitlement { e with IsFirstJob = true } year (lastDayOf year)
    let prorated = entitlement { e with IsFirstJob = false } year (lastDayOf year)

    accruing.Days <= prorated.Days

[<Property>]
let ``A year split between two employers gives the annual leave, or at most a day more`` (Year year) (NonNegativeInt split) =
    let lastMonth = 1 + split % 11
    let leaving = DateOnly(year, lastMonth, 1).AddMonths(1).AddDays(-1)
    let first = employment (DateOnly(year, 1, 1)) (Some leaving) 0 false
    let second = employment (leaving.AddDays 1) None lastMonth false
    let total = (entitlement first year (lastDayOf year)).Days + (entitlement second year (lastDayOf year)).Days

    20 <= total && total <= 21

[<Property>]
let ``Leave days are the working days of the norm`` (Period(first, last)) =
    Leave.WorkingDays(first, last) = WorkingTime.Norm(first, last).WorkingDays

[<Property>]
let ``The minutes of leave are its days at 8 hours`` (Employment e as generated) (NonNegativeInt offset) (NonNegativeInt day) =
    let year = yearNear generated offset
    let result = entitlement e year (DateOnly(year, 1, 1).AddDays(day % 365))

    result.Minutes = result.Days * 480

[<Property>]
let ``More working time never gives less leave, and full time gives the most`` (Employment e as generated) (Fraction a) (Fraction b) (NonNegativeInt offset) =
    let year = yearNear generated offset
    let (smaller, larger) = if a.Numerator * b.Denominator <= b.Numerator * a.Denominator then (a, b) else (b, a)
    let days fraction = (entitlement { e with WorkingTime = fraction } year (lastDayOf year)).Days

    days smaller <= days larger && days larger <= days WorkingTimeFraction.Full

[<Property>]
let ``Equal fractions give equal leave`` (Employment e as generated) (Fraction f) (NonNegativeInt offset) =
    let year = yearNear generated offset
    let expanded = fraction (f.Numerator * 2) (f.Denominator * 2)
    let days fraction = (entitlement { e with WorkingTime = fraction } year (lastDayOf year)).Days

    not expanded.IsValid || days f = days expanded

[<Property>]
let ``Part-time leave is the fraction of full-time leave, within the rounding of a day``(Employment e as generated) (Fraction f) (NonNegativeInt offset) =
    let year = yearNear generated offset
    let full = (entitlement { e with WorkingTime = WorkingTimeFraction.Full } year (lastDayOf year)).Days
    let part = (entitlement { e with WorkingTime = f } year (lastDayOf year)).Days

    // full - 1 < x ≤ full for the unrounded full-time days x, and x·f ≤ part < x·f + 1.
    (full - 1) * f.Numerator < part * f.Denominator && part * f.Denominator < full * f.Numerator + f.Denominator
