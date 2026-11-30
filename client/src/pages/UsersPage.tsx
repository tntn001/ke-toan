import { Badge, Button, Group, Modal, PasswordInput, Select, Stack, Switch, Table, TextInput } from '@mantine/core';
import { useDisclosure } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { api } from '../api/client';
import { ScreenHeader } from '../components/ScreenHeader';
import { fmtDateTime } from '../lib/format';

type UserRow = { id: string; username: string; fullName: string; role: string; roleName: string; isActive: boolean; createdAt: string };

const ROLES = [
  { value: 'Admin', label: 'Quản trị' },
  { value: 'ChiefAccountant', label: 'Kế toán trưởng' },
  { value: 'Accountant', label: 'Kế toán viên' },
  { value: 'HR', label: 'Nhân sự' },
  { value: 'Viewer', label: 'Chỉ xem' },
];

export function UsersPage() {
  const qc = useQueryClient();
  const { data = [] } = useQuery({ queryKey: ['users'], queryFn: () => api<UserRow[]>('/api/users') });
  const [opened, { open, close }] = useDisclosure(false);
  const [editing, setEditing] = useState<UserRow | null>(null);
  const [form, setForm] = useState({ username: '', fullName: '', password: '', role: 'Accountant', isActive: true });

  const save = useMutation({
    mutationFn: async () => {
      if (editing) {
        await api(`/api/users/${editing.id}`, { method: 'PUT', json: { fullName: form.fullName, role: form.role, isActive: form.isActive } });
        if (form.password) await api(`/api/users/${editing.id}/reset-password`, { method: 'POST', json: { newPassword: form.password } });
      } else {
        await api('/api/users', { method: 'POST', json: { username: form.username, fullName: form.fullName, password: form.password, role: form.role } });
      }
    },
    onSuccess: () => { notifications.show({ color: 'green', message: 'Đã lưu' }); close(); void qc.invalidateQueries({ queryKey: ['users'] }); },
    onError: (e: Error) => notifications.show({ color: 'red', message: e.message }),
  });

  const startNew = () => { setEditing(null); setForm({ username: '', fullName: '', password: '', role: 'Accountant', isActive: true }); open(); };
  const startEdit = (u: UserRow) => { setEditing(u); setForm({ username: u.username, fullName: u.fullName, password: '', role: u.role, isActive: u.isActive }); open(); };

  return (
    <>
      <ScreenHeader title="Người dùng" screenId="users" help="nguoi-dung" actions={<Button onClick={startNew}>Thêm người dùng</Button>} />
      <Table.ScrollContainer minWidth={600}>
        <Table striped highlightOnHover>
          <Table.Thead>
            <Table.Tr><Table.Th>Tên đăng nhập</Table.Th><Table.Th>Họ tên</Table.Th><Table.Th>Vai trò</Table.Th><Table.Th>Trạng thái</Table.Th><Table.Th>Ngày tạo</Table.Th><Table.Th /></Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {data.map((u) => (
              <Table.Tr key={u.id}>
                <Table.Td>{u.username}</Table.Td><Table.Td>{u.fullName}</Table.Td><Table.Td>{u.roleName}</Table.Td>
                <Table.Td>{u.isActive ? <Badge color="green">Hoạt động</Badge> : <Badge color="gray">Đã khóa</Badge>}</Table.Td>
                <Table.Td>{fmtDateTime(u.createdAt)}</Table.Td>
                <Table.Td><Button size="compact-sm" variant="subtle" onClick={() => startEdit(u)}>Sửa</Button></Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      </Table.ScrollContainer>
      <Modal opened={opened} onClose={close} title={editing ? 'Sửa người dùng' : 'Thêm người dùng'}>
        <Stack>
          <TextInput label="Tên đăng nhập" value={form.username} disabled={!!editing} onChange={(e) => setForm({ ...form, username: e.currentTarget.value })} />
          <TextInput label="Họ tên" value={form.fullName} onChange={(e) => setForm({ ...form, fullName: e.currentTarget.value })} />
          <Select label="Vai trò" data={ROLES} value={form.role} onChange={(v) => setForm({ ...form, role: v ?? 'Viewer' })} allowDeselect={false} />
          <PasswordInput label={editing ? 'Mật khẩu mới (để trống nếu không đổi)' : 'Mật khẩu'} description="Tối thiểu 8 ký tự, có chữ và số"
            value={form.password} onChange={(e) => setForm({ ...form, password: e.currentTarget.value })} />
          {editing && <Switch label="Đang hoạt động" checked={form.isActive} onChange={(e) => setForm({ ...form, isActive: e.currentTarget.checked })} />}
          <Group justify="flex-end"><Button onClick={() => save.mutate()} loading={save.isPending}>Lưu</Button></Group>
        </Stack>
      </Modal>
    </>
  );
}
