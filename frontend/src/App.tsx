import { Center, MantineProvider, Stack, Text, Title } from '@mantine/core'
import { theme } from './theme'

export function App() {
  return (
    <MantineProvider theme={theme} defaultColorScheme="light">
      <Center mih="100vh">
        <Stack align="center" gap="xs">
          <Title order={2}>HR System</Title>
          <Text c="dimmed">Aplikacja w przygotowaniu.</Text>
        </Stack>
      </Center>
    </MantineProvider>
  )
}
