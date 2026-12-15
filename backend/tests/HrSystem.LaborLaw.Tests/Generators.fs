namespace HrSystem.LaborLaw.Tests

open System
open Xunit
open FsCheck
open FsCheck.FSharp

/// A supported year.
type Year = Year of int

/// A period of up to about two years, in the supported years.
type Period = Period of first: DateOnly * last: DateOnly

/// An employment that starts in 1991–2100, may have ended, with any prior seniority up to 25 years,
/// full time in half of the cases and any supported fraction of it in the others.
type Employment = Employment of HrSystem.LaborLaw.LeaveEmployment

/// A supported working time fraction.
type Fraction = Fraction of HrSystem.LaborLaw.WorkingTimeFraction

module internal Fractions =

    /// Every supported fraction, also unreduced ones such as 2/4.
    let all =
        [ for denominator in 1 .. HrSystem.LaborLaw.WorkingTimeFraction.MaxDenominator do
              for numerator in 1 .. denominator do
                  let fraction: HrSystem.LaborLaw.WorkingTimeFraction =
                      { Numerator = numerator; Denominator = denominator }

                  if fraction.IsValid then
                      fraction ]

/// Generators for the property tests, registered with `[<Properties(Arbitrary = ...)>]`.
type Generators =
    static member Year() : Arbitrary<Year> =
        Gen.choose (1990, 2400) |> Gen.map Year |> Arb.fromGen

    static member Fraction() : Arbitrary<Fraction> =
        Gen.elements Fractions.all |> Gen.map Fraction |> Arb.fromGen

    static member Employment() : Arbitrary<Employment> =
        gen {
            let! hire = Gen.choose (DateOnly(1991, 1, 1).DayNumber, DateOnly(2100, 12, 31).DayNumber)
            let! length = Gen.choose (0, 6000)
            let! hasEnded = Gen.elements [ true; false ]
            let! priorMonths = Gen.choose (0, 300)
            let! isFirstJob = Gen.elements [ true; false ]
            let! workingTime =
                Gen.oneof [ Gen.constant HrSystem.LaborLaw.WorkingTimeFraction.Full; Gen.elements Fractions.all ]
            let hireDate = DateOnly.FromDayNumber hire

            return
                Employment
                    { HireDate = hireDate
                      EndDate = if hasEnded then Nullable(hireDate.AddDays length) else Nullable()
                      PriorSeniorityMonths = priorMonths
                      IsFirstJob = isFirstJob
                      WorkingTime = workingTime }
        }
        |> Arb.fromGen

    static member Period() : Arbitrary<Period> =
        let start = Gen.choose (DateOnly(1990, 1, 1).DayNumber, DateOnly(2400, 1, 1).DayNumber)
        let length = Gen.choose (0, 800)

        Gen.map2 (fun start length -> Period(DateOnly.FromDayNumber start, DateOnly.FromDayNumber(start + length))) start length
        |> Arb.fromGen

[<AutoOpen>]
module Assertions =

    /// Assert.Equal with the type fixed, so that F# does not have to pick among its overloads.
    let equal<'T> (expected: 'T) (actual: 'T) = Assert.Equal<'T>(expected, actual)
