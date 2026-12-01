import { Code, Group, Pagination, Table, Text } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { api } from '../api/client';
import { ScreenHeader } from '../components/ScreenHeader';
import { fmtDateTime } from '../lib/format';

type AuditRow = { id: number; at: string; username: string | null; action: string; entity: string; entityId: string | null; changes: string | null };

const ACTIONS: Record<string, string> = {
  Created: 'Thêm', Updated: 'Sửa', Deleted: 'Xóa', Login: 'Đăng nhập', LoginFailed: 'Đăng nhập sai',
  Posted: 'Ghi sổ', Unposted: 'Bỏ ghi sổ', Locked: 'Khóa sổ', Unlocked: 'Mở khóa sổ',
};

export function AuditPage() {
  const [page, setPage] = useState(1);
  const pageSize = 50;
  const { data } = useQuery({
    queryKey: ['audit', page],
    queryFn: () => api<{ total: number; items: AuditRow[] }>(`/api/audit?page=${page}&pageSize=${pageSize}`),
  });
  return (
    <>
      <ScreenHeader title="Nhật ký thao tác" screenId="audit" help="nhat-ky" />
      <Table.ScrollContainer minWidth={800}>
        <Table striped>
          <Table.Thead><Table.Tr><Table.Th>Thời gian</Table.Th><Table.Th>Người dùng</Table.Th><Table.Th>Thao tác</Table.Th><Table.Th>Đối tượng</Table.Th><Table.Th>Thay đổi</Table.Th></Table.Tr></Table.Thead>
          <Table.Tbody>
            {data?.items.map((a) => (
              <Table.Tr key={a.id}>
                <Table.Td>{fmtDateTime(a.at)}</Table.Td>
                <Table.Td>{a.username ?? <Text c="dimmed" size="sm">hệ thống</Text>}</Table.Td>
                <Table.Td>{ACTIONS[a.action] ?? a.action}</Table.Td>
                <Table.Td>{a.entity}</Table.Td>
                <Table.Td>{a.changes && <Code block style={{ maxWidth: 480, whiteSpace: 'pre-wrap' }}>{a.changes}</Code>}</Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      </Table.ScrollContainer>
      {data && data.total > pageSize && (
        <Group justify="center" mt="md"><Pagination total={Math.ceil(data.total / pageSize)} value={page} onChange={setPage} /></Group>
      )}
    </>
  );
}
