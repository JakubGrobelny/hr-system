import { Text } from '@mantine/core'
import type { ReactNode } from 'react'

/** A labelled value on a details page. */
export function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div>
      <Text size="xs" c="dimmed" tt="uppercase" fw={700}>
        {label}
      </Text>
      {children}
    </div>
  )
}
