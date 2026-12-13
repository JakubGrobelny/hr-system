import { Text, type TextProps } from '@mantine/core'
import { useEffect, useState } from 'react'
import { formatElapsed } from './week'

/** Time since `startedAt` (an ISO timestamp), updated every second. */
export function Elapsed({ startedAt, ...props }: { startedAt: string } & TextProps) {
  const [now, setNow] = useState(() => Date.now())

  useEffect(() => {
    const interval = setInterval(() => setNow(Date.now()), 1000)
    return () => clearInterval(interval)
  }, [])

  return (
    <Text ff="monospace" {...props}>
      {formatElapsed((now - Date.parse(startedAt)) / 1000)}
    </Text>
  )
}
