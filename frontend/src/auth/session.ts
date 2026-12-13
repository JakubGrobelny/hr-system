import type { Query, QueryClient } from '@tanstack/react-query'
import { authKeys, type CurrentUser } from './authApi'

const isAuthQuery = (query: Query) => query.queryKey[0] === authKeys.me[0]

/** Drops all data cached for a user, except the auth query, whose observer in AuthProvider must stay attached. */
function forgetUserData(queryClient: QueryClient) {
  queryClient.removeQueries({ predicate: (query) => !isAuthQuery(query) })
  queryClient.getMutationCache().clear()
}

/**
 * Makes `user` the signed-in user. Data cached for whoever was signed in before (e.g. until their
 * session expired) is dropped first, so it never shows up for this user.
 */
export function startSession(queryClient: QueryClient, user: CurrentUser) {
  forgetUserData(queryClient)
  queryClient.setQueryData(authKeys.me, user)
}

/**
 * Forgets the signed-in user and their data. The auth query is set to null, not removed:
 * `queryClient.clear()` would detach AuthProvider's observer from the cache, and the app would go
 * on showing the previous user.
 */
export function endSession(queryClient: QueryClient) {
  queryClient.setQueryData(authKeys.me, null)
  forgetUserData(queryClient)
}
