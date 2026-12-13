import { QueryClient, QueryObserver } from '@tanstack/react-query'
import { describe, expect, it } from 'vitest'
import { authKeys, type CurrentUser } from './authApi'
import { endSession, startSession } from './session'

const anna: CurrentUser = {
  id: 'u1',
  email: 'anna@hr.local',
  employeeId: 'e1',
  firstName: 'Anna',
  lastName: 'Nowak',
  roles: ['Employee'],
}
const piotr: CurrentUser = { ...anna, id: 'u2', email: 'piotr@hr.local', employeeId: 'e2', firstName: 'Piotr' }

/** Observes the auth query the way AuthProvider does; returns the latest user it was told about. */
function observeUser(queryClient: QueryClient) {
  const observer = new QueryObserver<CurrentUser | null>(queryClient, { queryKey: authKeys.me, enabled: false })
  let latest = observer.getCurrentResult().data
  observer.subscribe((result) => {
    latest = result.data
  })
  return () => latest
}

// Observers are notified on a zero-delay timer.
const notified = () => new Promise((resolve) => setTimeout(resolve, 0))

describe('endSession', () => {
  it('tells the observer of the auth query that nobody is signed in', async () => {
    const queryClient = new QueryClient()
    queryClient.setQueryData(authKeys.me, anna)
    const currentUser = observeUser(queryClient)

    endSession(queryClient)
    await notified()

    expect(currentUser()).toBeNull()
  })

  it("drops the user's cached data", () => {
    const queryClient = new QueryClient()
    queryClient.setQueryData(authKeys.me, anna)
    queryClient.setQueryData(['timeTracking', 'timer'], { id: 't1' })

    endSession(queryClient)

    expect(queryClient.getQueryData(['timeTracking', 'timer'])).toBeUndefined()
  })
})

describe('startSession', () => {
  it('drops data left by the previous user and tells the observer about the new one', async () => {
    const queryClient = new QueryClient()
    queryClient.setQueryData(authKeys.me, null)
    queryClient.setQueryData(['timeTracking', 'timer'], { id: 't1' })
    const currentUser = observeUser(queryClient)

    startSession(queryClient, piotr)
    await notified()

    expect(currentUser()).toEqual(piotr)
    expect(queryClient.getQueryData(['timeTracking', 'timer'])).toBeUndefined()
  })
})
