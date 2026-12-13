import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useCallback, useMemo, type ReactNode } from 'react'
import { authApi, authKeys, type LoginRequest } from './authApi'
import { AuthContext, type AuthContextValue } from './AuthContext'
import { hasAnyRole, type Role } from './roles'
import { endSession, startSession } from './session'

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient()
  const { data: user = null, isPending } = useQuery({
    queryKey: authKeys.me,
    queryFn: authApi.me,
    staleTime: Infinity,
  })

  const login = useCallback(
    async (request: LoginRequest) => {
      const signedIn = await authApi.login(request)
      startSession(queryClient, signedIn)
      return signedIn
    },
    [queryClient],
  )

  const logout = useCallback(async () => {
    try {
      await authApi.logout()
    } finally {
      endSession(queryClient)
    }
  }, [queryClient])

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      isLoading: isPending,
      login,
      logout,
      hasAnyRole: (...roles: Role[]) => !!user && hasAnyRole(user.roles, roles),
    }),
    [user, isPending, login, logout],
  )

  return <AuthContext value={value}>{children}</AuthContext>
}
