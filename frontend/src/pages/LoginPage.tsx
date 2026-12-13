import { Alert, Button, Center, Checkbox, Paper, PasswordInput, Stack, Text, TextInput, Title } from '@mantine/core'
import { IconAlertCircle } from '@tabler/icons-react'
import { useMutation } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Navigate, useLocation, useNavigate } from 'react-router'
import { getErrorMessage } from '../api/client'
import { useAuth } from '../auth/AuthContext'

/** Navigation state of the login page. */
export interface LoginLocationState {
  /** Page to return to after signing in; set when a page required a session. */
  from?: string
  /** Set by the sign-out action. */
  signedOut?: boolean
}

export function LoginPage() {
  const { user, login } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const state = location.state as LoginLocationState | null
  const redirectTo = state?.from ?? '/'

  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [rememberMe, setRememberMe] = useState(false)

  const mutation = useMutation({
    mutationFn: login,
    onSuccess: () => navigate(redirectTo, { replace: true }),
  })

  // A signed-in user has nothing to do here. Right after signing out, though, the router gets here
  // a moment before the signed-out state does (query observers are notified on a timer), so the
  // previous user may still be set for a render.
  if (user && !state?.signedOut) {
    return <Navigate to={redirectTo} replace />
  }

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    mutation.mutate({ email, password, rememberMe })
  }

  return (
    <Center mih="100vh" bg="gray.0" p="md">
      <Paper withBorder shadow="sm" radius="md" p="xl" w="100%" maw={400}>
        <form onSubmit={handleSubmit}>
          <Stack>
            <div>
              <Title order={2}>HR System</Title>
              <Text c="dimmed" size="sm">
                Zaloguj się, aby kontynuować
              </Text>
            </div>

            {mutation.isError && (
              <Alert color="red" icon={<IconAlertCircle size={18} />}>
                {getErrorMessage(mutation.error)}
              </Alert>
            )}

            <TextInput
              label="E-mail"
              type="email"
              autoComplete="username"
              required
              value={email}
              onChange={(event) => setEmail(event.currentTarget.value)}
            />
            <PasswordInput
              label="Hasło"
              autoComplete="current-password"
              required
              value={password}
              onChange={(event) => setPassword(event.currentTarget.value)}
            />
            <Checkbox
              label="Zapamiętaj mnie"
              checked={rememberMe}
              onChange={(event) => setRememberMe(event.currentTarget.checked)}
            />
            <Button type="submit" loading={mutation.isPending} fullWidth>
              Zaloguj
            </Button>
          </Stack>
        </form>
      </Paper>
    </Center>
  )
}
