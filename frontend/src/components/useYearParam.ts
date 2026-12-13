import { useSearchParams } from 'react-router'
import { firstYear, lastYear } from '../features/calendar/api'

/**
 * The year shown by a page, kept in the URL's `year` parameter so it survives a reload and can be
 * linked to. Without the parameter, or with an unsupported one, it is `currentYear`, which is
 * then left out of the URL.
 */
export function useYearParam(currentYear: number): [number, (year: number) => void] {
  const [params, setParams] = useSearchParams()
  const yearParam = Number(params.get('year'))
  const year = Number.isInteger(yearParam) && yearParam >= firstYear && yearParam <= lastYear ? yearParam : currentYear

  const setYear = (next: number) =>
    setParams(
      (current) => {
        const nextParams = new URLSearchParams(current)
        if (next === currentYear) nextParams.delete('year')
        else nextParams.set('year', String(next))
        return nextParams
      },
      { replace: true },
    )

  return [year, setYear]
}
