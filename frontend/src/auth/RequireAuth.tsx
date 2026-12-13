import { Center, Loader } from '@mantine/core'
import { Navigate, Outlet, useLocation } from 'react-router'
import type { LoginLocationState } from '../pages/LoginPage'
import { useAuth } from './AuthContext'

/** Route guard: renders child routes only for signed-in users. */
export function RequireAuth() {
  const { user, isLoading } = useAuth()
  const location = useLocation()

  if (isLoading) {
    return (
      <Center h="100vh">
        <Loader />
      </Center>
    )
  }

  if (!user) {
    return <Navigate to="/login" replace state={{ from: location.pathname } satisfies LoginLocationState} />
  }

  return <Outlet />
}
