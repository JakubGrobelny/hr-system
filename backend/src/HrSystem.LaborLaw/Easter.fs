namespace HrSystem.LaborLaw

open System

/// Easter Sunday, which the movable public holidays are counted from.
module internal Easter =

    /// Easter Sunday of a Gregorian year, by the anonymous Gregorian algorithm (Meeus/Jones/Butcher).
    let sunday (year: int) : DateOnly =
        let a = year % 19
        let b, c = year / 100, year % 100
        let d, e = b / 4, b % 4
        let f = (b + 8) / 25
        let g = (b - f + 1) / 3
        let h = (19 * a + b - d - g + 15) % 30
        let i, k = c / 4, c % 4
        let l = (32 + 2 * e + 2 * i - h - k) % 7
        let m = (a + 11 * h + 22 * l) / 451
        let monthAndDay = h + l - 7 * m + 114
        DateOnly(year, monthAndDay / 31, monthAndDay % 31 + 1)
