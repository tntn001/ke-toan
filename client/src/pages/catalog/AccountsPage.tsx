import { Badge, Button, Checkbox, Group, Modal, Select, Stack, Switch, Table, Text, TextInput, Textarea } from '@mantine/core';
import { useDisclosure } from '@mantine/hooks';
import { useMemo, useState } from 'react';
import { api } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { AccountSelect } from '../../components/Pickers';
import { ScreenHeader } from '../../components/ScreenHeader';
import { useAccounts, type Account } from '../../hooks/catalog';
import { useSave } from '../../hooks/useSave';

const NATURES = [
  { value: 'Debit', label: 'Dư Nợ' },
  { value: 'Credit', label: 'Dư Có' },
  { value: 'Both', label: 'Lưỡng tính' },
  { value: 'None', label: 'Không có số dư' },
];
const natureLabel = (n: string) => NATURES.find((x) => x.value === n)?.label ?? n;

type Form = { code: string; name: string; parentCode: string | null; nature: string | null; trackPartner: boolean; trackProject: boolean; isForeignCurrency: boolean; isActive: boolean; note: string };
const empty: Form = { code: '', name: '', parentCode: null, nature: null, trackPartner: false, trackProject: false, isForeignCurrency: false, isActive: true, note: '' };

export function AccountsPage() {
  const { can } = useAuth();
  const { data = [] } = useAccounts();
  const [q, setQ] = useState('');
  const [showInactive, setShowInactive] = useState(false);
  const [opened, { open, close }] = useDisclosure(false);
  const [editing, setEditing] = useState<Account | null>(null);
  const [form, setForm] = useState<Form>(empty);
  const editable = can('settings.manage');

  const rows = useMemo(() => {
    const s = q.trim().toLowerCase();
    return data.filter((a) => (showInactive || a.isActive) && (!s || a.code.startsWith(s) || a.name.toLowerCase().includes(s)));
  }, [data, q, showInactive]);

  const save = useSave(async () => {
    const body = { ...form, note: form.note || null };
    if (editing) await api(`/api/accounts/${editing.code}`, { method: 'PUT', json: body });
    else await api('/api/accounts', { method: 'POST', json: body });
  }, { invalidate: [['accounts']], onSuccess: close });
  const remove = useSave((code: string) => api(`/api/accounts/${code}`, { method: 'DELETE' }), { invalidate: [['accounts']], success: 'Đã xóa', onSuccess: close });

  const startNew = (parent?: Account) => {
    setEditing(null);
    setForm({ ...empty, parentCode: parent?.code ?? null, code: parent?.code ?? '', trackPartner: parent?.trackPartner ?? false, trackProject: parent?.trackProject ?? false, isForeignCurrency: parent?.isForeignCurrency ?? false });
    open();
  };
  const startEdit = (a: Account) => {
    setEditing(a);
    setForm({ code: a.code, name: a.name, parentCode: a.parentCode, nature: a.nature, trackPartner: a.trackPartner, trackProject: a.trackProject, isForeignCurrency: a.isForeignCurrency, isActive: a.isActive, note: a.note ?? '' });
    open();
  };

  return (
    <>
      <ScreenHeader title="Hệ thống tài khoản" screenId="accounts" help="he-thong-tai-khoan"
        actions={editable && <Button onClick={() => startNew()}>Mở TK chi tiết</Button>} />
      <Group mb="md">
        <TextInput placeholder="Tìm số hiệu hoặc tên" value={q} onChange={(e) => setQ(e.currentTarget.value)} w={280} />
        <Checkbox label="Hiện TK ngừng sử dụng" checked={showInactive} onChange={(e) => setShowInactive(e.currentTarget.checked)} />
      </Group>
      <Table.ScrollContainer minWidth={700}>
        <Table striped highlightOnHover>
          <Table.Thead>
            <Table.Tr><Table.Th w={110}>Số hiệu</Table.Th><Table.Th>Tên tài khoản</Table.Th><Table.Th w={120}>Tính chất</Table.Th><Table.Th w={220}>Theo dõi</Table.Th><Table.Th w={140} /></Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {rows.map((a) => (
              <Table.Tr key={a.code} opacity={a.isActive ? 1 : 0.5}>
                <Table.Td fw={a.level === 1 ? 700 : 400} pl={8 + (a.level - 1) * 14}>{a.code}</Table.Td>
                <Table.Td fw={a.level === 1 ? 700 : 400}>
                  {a.name}
                  {a.note && <Text size="xs" c="dimmed">{a.note}</Text>}
                </Table.Td>
                <Table.Td>{natureLabel(a.nature)}</Table.Td>
                <Table.Td>
                  <Group gap={4}>
                    {a.trackPartner && <Badge size="xs" variant="light">Đối tượng</Badge>}
                    {a.trackProject && <Badge size="xs" variant="light" color="grape">Dự án</Badge>}
                    {a.isForeignCurrency && <Badge size="xs" variant="light" color="orange">Ngoại tệ</Badge>}
                    {!a.isActive && <Badge size="xs" color="gray">Ngừng dùng</Badge>}
                  </Group>
                </Table.Td>
                <Table.Td>
                  {editable && (
                    <Group gap={4} justify="flex-end">
                      <Button size="compact-xs" variant="subtle" onClick={() => startEdit(a)}>Sửa</Button>
                      <Button size="compact-xs" variant="subtle" onClick={() => startNew(a)}>+ Con</Button>
                    </Group>
                  )}
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      </Table.ScrollContainer>

      <Modal opened={opened} onClose={close} title={editing ? `Sửa tài khoản ${editing.code}` : 'Mở tài khoản chi tiết'}>
        <Stack>
          {!editing && (
            <AccountSelect all label="Tài khoản cha" value={form.parentCode} required
              onChange={(v) => setForm({ ...form, parentCode: v, code: v && !form.code.startsWith(v) ? v : form.code })} />
          )}
          <TextInput label="Số hiệu" value={form.code} disabled={!!editing} required
            description={!editing && form.parentCode ? `Bắt đầu bằng ${form.parentCode}, ví dụ ${form.parentCode}1` : undefined}
            onChange={(e) => setForm({ ...form, code: e.currentTarget.value.trim() })} />
          <TextInput label="Tên tài khoản" value={form.name} disabled={editing?.isSystem} required onChange={(e) => setForm({ ...form, name: e.currentTarget.value })} />
          <Select label="Tính chất" data={NATURES} value={form.nature} placeholder="Theo tài khoản cha" clearable onChange={(v) => setForm({ ...form, nature: v })} />
          <Switch label="Theo dõi chi tiết theo đối tượng (khách hàng, NCC, nhân viên)" checked={form.trackPartner} onChange={(e) => setForm({ ...form, trackPartner: e.currentTarget.checked })} />
          <Switch label="Theo dõi theo dự án / sản phẩm" checked={form.trackProject} onChange={(e) => setForm({ ...form, trackProject: e.currentTarget.checked })} />
          <Switch label="Có số dư ngoại tệ" checked={form.isForeignCurrency} onChange={(e) => setForm({ ...form, isForeignCurrency: e.currentTarget.checked })} />
          {editing && <Switch label="Đang sử dụng" checked={form.isActive} onChange={(e) => setForm({ ...form, isActive: e.currentTarget.checked })} />}
          <Textarea label="Ghi chú" value={form.note} onChange={(e) => setForm({ ...form, note: e.currentTarget.value })} autosize minRows={1} />
          <Group justify="space-between">
            {editing && !editing.isSystem ? <Button color="red" variant="subtle" onClick={() => remove.mutate(editing.code)} loading={remove.isPending}>Xóa</Button> : <span />}
            <Button onClick={() => save.mutate()} loading={save.isPending}>Lưu</Button>
          </Group>
        </Stack>
      </Modal>
    </>
  );
}
