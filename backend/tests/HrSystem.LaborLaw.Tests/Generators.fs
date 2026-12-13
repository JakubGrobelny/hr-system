namespace HrSystem.LaborLaw.Tests

open System
open Xunit
open FsCheck
open FsCheck.FSharp

/// A supported year.
type Year = Year of int

/// A period of up to about two years, in the supported years.
type Period = Period of first: DateOnly * last: DateOnly

/// Generators for the property tests, registered with `[<Properties(Arbitrary = ...)>]`.
type Generators =
    static member Year() : Arbitrary<Year> =
        Gen.choose (1990, 2400) |> Gen.map Year |> Arb.fromGen

    static member Period() : Arbitrary<Period> =
        let start = Gen.choose (DateOnly(1990, 1, 1).DayNumber, DateOnly(2400, 1, 1).DayNumber)
        let length = Gen.choose (0, 800)

        Gen.map2 (fun start length -> Period(DateOnly.FromDayNumber start, DateOnly.FromDayNumber(start + length))) start length
        |> Arb.fromGen

[<AutoOpen>]
module Assertions =

    /// Assert.Equal with the type fixed, so that F# does not have to pick among its overloads.
    let equal<'T> (expected: 'T) (actual: 'T) = Assert.Equal<'T>(expected, actual)
