import { Badge, Button, Table, Text } from '@mantine/core'
import { IconUserX } from '@tabler/icons-react'
import { useState } from 'react'
import { useNotifyingMutation } from '../../api/useNotifyingMutation'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { formatDateRange, formatTimestamp } from '../../format'
import { approvalKeys } from '../approvals/api'
import { EmployeeLink } from '../organization/EmployeeTable'
import { deputiesApi, deputyKeys, type DeputyAssignment } from './api'
import { deputyStatusColors, deputyStatusLabels } from './deputies'

interface DeputyAssignmentTableProps {
  assignments: DeputyAssignment[]
  emptyText: string
  /** Show whom the deputy stands in for; leave out where it is the signed-in user. */
  showPrincipal?: boolean
  /** Show the deputy; leave out where it is the signed-in user. */
  showDeputy?: boolean
}

/** Deputy assignments, earliest first, with an action to revoke the ones the signed-in user may revoke. */
export function DeputyAssignmentTable({
  assignments,
  emptyText,
  showPrincipal = false,
  showDeputy = false,
}: DeputyAssignmentTableProps) {
  const [revoking, setRevoking] = useState<DeputyAssignment | null>(null)
  const revoke = useNotifyingMutation({
    mutationFn: deputiesApi.revoke,
    invalidates: [deputyKeys.all, approvalKeys.all],
    successMessage: 'Odwołano zastępstwo.',
    onSuccess: () => setRevoking(null),
    notifyOnError: true,
  })

  if (assignments.length === 0) {
    return (
      <Text c="dimmed" size="sm" px="md" pb="md">
        {emptyText}
      </Text>
    )
  }

  return (
    <>
      <Table.ScrollContainer minWidth={640}>
        <Table verticalSpacing="sm">
          <Table.Thead>
            <Table.Tr>
              {showPrincipal && <Table.Th>Przełożony</Table.Th>}
              {showDeputy && <Table.Th>Zastępca</Table.Th>}
              <Table.Th>Termin</Table.Th>
              <Table.Th>Status</Table.Th>
              <Table.Th>Wyznaczył(a)</Table.Th>
              <Table.Th />
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {assignments.map((assignment) => (
              <Table.Tr key={assignment.id}>
                {showPrincipal && (
                  <Table.Td>
                    <EmployeeLink employee={assignment.principal} />
                  </Table.Td>
                )}
                {showDeputy && (
                  <Table.Td>
                    <EmployeeLink employee={assignment.deputy} />
                  </Table.Td>
                )}
                <Table.Td>{formatDateRange(assignment.startDate, assignment.endDate)}</Table.Td>
                <Table.Td>
                  <Badge color={deputyStatusColors[assignment.status]} variant="light">
                    {deputyStatusLabels[assignment.status]}
                  </Badge>
                  {assignment.revokedBy && assignment.revokedAt && (
                    <Text size="xs" c="dimmed" mt={4}>
                      {assignment.revokedBy.name}, {formatTimestamp(assignment.revokedAt)}
                    </Text>
                  )}
                </Table.Td>
                <Table.Td>
                  <Text size="sm">{assignment.createdBy.name}</Text>
                  <Text size="xs" c="dimmed">
                    {formatTimestamp(assignment.createdAt)}
                  </Text>
                </Table.Td>
                <Table.Td ta="right">
                  {assignment.canRevoke && (
                    <Button
                      size="xs"
                      variant="subtle"
                      color="red"
                      leftSection={<IconUserX size={14} />}
                      onClick={() => setRevoking(assignment)}
                    >
                      Odwołaj
                    </Button>
                  )}
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      </Table.ScrollContainer>

      <ConfirmDialog
        opened={revoking !== null}
        title="Odwołać zastępstwo?"
        confirmLabel="Odwołaj zastępstwo"
        loading={revoke.isPending}
        onConfirm={() => revoking && revoke.mutate(revoking.id)}
        onClose={() => setRevoking(null)}
      >
        {revoking &&
          (revoking.status === 'Active'
            ? `${revoking.deputy.name} od razu przestanie zatwierdzać wnioski w zastępstwie. `
            : `Zaplanowane zastępstwo (${formatDateRange(revoking.startDate, revoking.endDate)}) nie rozpocznie się. `)}
        Zastępca dostanie powiadomienie.
      </ConfirmDialog>
    </>
  )
}
