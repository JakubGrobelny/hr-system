import { Badge, Button, Table, Text } from '@mantine/core'
import { IconArrowBackUp } from '@tabler/icons-react'
import { formatDateRange, formatTimestamp } from '../../format'
import { absenceStatusColors, absenceStatusLabels, absenceTypeLabels, formatHours } from './absenceTypes'
import type { AbsenceRequest } from './api'

interface AbsenceRequestTableProps {
  requests: AbsenceRequest[]
  emptyText: string
  /** Offered for the requests the signed-in user can withdraw; omit for a read-only list. */
  onCancel?: (request: AbsenceRequest) => void
}

/** Absence requests of one employee, newest period first, with their status and decision. */
export function AbsenceRequestTable({ requests, emptyText, onCancel }: AbsenceRequestTableProps) {
  if (requests.length === 0) {
    return (
      <Text c="dimmed" size="sm" px="md" pb="md">
        {emptyText}
      </Text>
    )
  }

  return (
    <Table.ScrollContainer minWidth={760}>
      <Table verticalSpacing="sm">
        <Table.Thead>
          <Table.Tr>
            <Table.Th>Rodzaj</Table.Th>
            <Table.Th>Termin</Table.Th>
            <Table.Th ta="right">Dni robocze</Table.Th>
            <Table.Th>Status</Table.Th>
            <Table.Th>Złożono</Table.Th>
            {onCancel && <Table.Th />}
          </Table.Tr>
        </Table.Thead>
        <Table.Tbody>
          {requests.map((request) => (
            <Table.Tr key={request.id}>
              <Table.Td>
                <Text size="sm" fw={500}>
                  {absenceTypeLabels[request.type]}
                </Text>
                {request.comment && (
                  <Text size="xs" c="dimmed" style={{ whiteSpace: 'pre-wrap' }}>
                    {request.comment}
                  </Text>
                )}
              </Table.Td>
              <Table.Td>{formatDateRange(request.startDate, request.endDate)}</Table.Td>
              <Table.Td ta="right">
                {request.workingDays}
                <Text size="xs" c="dimmed">
                  {formatHours(request.workingMinutes)}
                </Text>
              </Table.Td>
              <Table.Td>
                <Badge color={absenceStatusColors[request.status]} variant="light">
                  {absenceStatusLabels[request.status]}
                </Badge>
                <Decision request={request} />
              </Table.Td>
              <Table.Td>{formatTimestamp(request.createdAt)}</Table.Td>
              {onCancel && (
                <Table.Td ta="right">
                  {request.canCancel && (
                    <Button
                      size="xs"
                      variant="subtle"
                      color="red"
                      leftSection={<IconArrowBackUp size={14} />}
                      onClick={() => onCancel(request)}
                    >
                      Wycofaj
                    </Button>
                  )}
                </Table.Td>
              )}
            </Table.Tr>
          ))}
        </Table.Tbody>
      </Table>
    </Table.ScrollContainer>
  )
}

/** Who decided and when; why a request was rejected. */
function Decision({ request }: { request: AbsenceRequest }) {
  return (
    <>
      {request.decidedBy && request.decidedAt && (
        <Text size="xs" c="dimmed" mt={4}>
          {request.decidedBy.name}, {formatTimestamp(request.decidedAt)}
        </Text>
      )}
      {request.cancelledAt && (
        <Text size="xs" c="dimmed" mt={4}>
          Wycofano {formatTimestamp(request.cancelledAt)}
        </Text>
      )}
      {request.decisionComment && (
        <Text size="xs" c="red" mt={4} style={{ whiteSpace: 'pre-wrap' }}>
          {request.decisionComment}
        </Text>
      )}
    </>
  )
}
