import { Badge, Button, Group, Modal, Select, SimpleGrid, Stack, Table, TextInput, Textarea } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useDisclosure } from '@mantine/hooks';
import { useState } from 'react';
import { api } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { MoneyInput, PartnerSelect } from '../../components/Pickers';
import { ScreenHeader } from '../../components/ScreenHeader';
import { usePartners, useProjects, type Project } from '../../hooks/catalog';
import { useSave } from '../../hooks/useSave';
import { fmtDate, fmtMoney, isoDate } from '../../lib/format';

const STATUS = [
  { value: 'Active', label: 'Đang thực hiện', color: 'green' },
  { value: 'Paused', label: 'Tạm dừng', color: 'yellow' },
  { value: 'Closed', label: 'Đã đóng', color: 'gray' },
];

type Form = { code: string; name: string; kind: string | null; customerId: string | null; startDate: string | null; endDate: string | null; budget: number | string | null; status: string; note: string };
const empty: Form = { code: '', name: '', kind: 'Game', customerId: null, startDate: null, endDate: null, budget: null, status: 'Active', note: '' };

export function ProjectsPage() {
  const { can } = useAuth();
  const { data = [] } = useProjects();
  const { data: partners = [] } = usePartners();
  const [opened, { open, close }] = useDisclosure(false);
  const [editing, setEditing] = useState<Project | null>(null);
  const [form, setForm] = useState<Form>(empty);
  const editable = can('accounting.edit');
  const set = <K extends keyof Form>(k: K, v: Form[K]) => setForm((f) => ({ ...f, [k]: v }));

  const save = useSave(async () => {
    const body = { ...form, budget: form.budget === '' || form.budget === null ? null : Number(form.budget), startDate: isoDate(form.startDate), endDate: isoDate(form.endDate), note: form.note || null };
    if (editing) await api(`/api/projects/${editing.id}`, { method: 'PUT', json: body });
    else await api('/api/projects', { method: 'POST', json: body });
  }, { invalidate: [['projects']], onSuccess: close });
  const remove = useSave((id: string) => api(`/api/projects/${id}`, { method: 'DELETE' }), { invalidate: [['projects']], success: 'Đã xóa', onSuccess: close });

  const startNew = () => { setEditing(null); setForm(empty); open(); };
  const startEdit = (p: Project) => { setEditing(p); setForm({ ...p, note: p.note ?? '' }); open(); };

  return (
    <>
      <ScreenHeader title="Dự án / sản phẩm" screenId="projects" help="du-an" actions={editable && <Button onClick={startNew}>Thêm dự án</Button>} />
      <Table.ScrollContainer minWidth={800}>
        <Table striped highlightOnHover>
          <Table.Thead>
            <Table.Tr><Table.Th>Mã</Table.Th><Table.Th>Tên</Table.Th><Table.Th>Loại</Table.Th><Table.Th>Khách hàng</Table.Th><Table.Th>Thời gian</Table.Th><Table.Th ta="right">Ngân sách</Table.Th><Table.Th>Trạng thái</Table.Th><Table.Th /></Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {data.map((p) => {
              const st = STATUS.find((s) => s.value === p.status);
              return (
                <Table.Tr key={p.id}>
                  <Table.Td>{p.code}</Table.Td><Table.Td>{p.name}</Table.Td><Table.Td>{p.kind}</Table.Td>
                  <Table.Td>{partners.find((x) => x.id === p.customerId)?.name}</Table.Td>
                  <Table.Td>{fmtDate(p.startDate)}{p.endDate ? ` – ${fmtDate(p.endDate)}` : ''}</Table.Td>
                  <Table.Td ta="right">{fmtMoney(p.budget)}</Table.Td>
                  <Table.Td><Badge variant="light" color={st?.color}>{st?.label}</Badge></Table.Td>
                  <Table.Td>{editable && <Button size="compact-xs" variant="subtle" onClick={() => startEdit(p)}>Sửa</Button>}</Table.Td>
                </Table.Tr>
              );
            })}
          </Table.Tbody>
        </Table>
      </Table.ScrollContainer>
      <Modal opened={opened} onClose={close} title={editing ? 'Sửa dự án' : 'Thêm dự án'} size="lg">
        <Stack>
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <TextInput label="Mã" value={form.code} required onChange={(e) => set('code', e.currentTarget.value)} />
            <Select label="Loại" data={['Game', 'Hình ảnh', 'Nội bộ', 'Khác']} value={form.kind} onChange={(v) => set('kind', v)} clearable />
          </SimpleGrid>
          <TextInput label="Tên" value={form.name} required onChange={(e) => set('name', e.currentTarget.value)} />
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <PartnerSelect label="Khách hàng" value={form.customerId} onChange={(v) => set('customerId', v)} />
            <Select label="Trạng thái" data={STATUS} value={form.status} onChange={(v) => set('status', v ?? 'Active')} allowDeselect={false} />
            <DatePickerInput label="Bắt đầu" valueFormat="DD/MM/YYYY" clearable value={form.startDate} onChange={(v) => set('startDate', v)} />
            <DatePickerInput label="Kết thúc" valueFormat="DD/MM/YYYY" clearable value={form.endDate} onChange={(v) => set('endDate', v)} />
            <MoneyInput label="Ngân sách (VND)" value={form.budget ?? ''} onChange={(v) => set('budget', v)} />
          </SimpleGrid>
          <Textarea label="Ghi chú" value={form.note} onChange={(e) => set('note', e.currentTarget.value)} autosize minRows={1} />
          <Group justify="space-between">
            {editing ? <Button color="red" variant="subtle" onClick={() => remove.mutate(editing.id)} loading={remove.isPending}>Xóa</Button> : <span />}
            <Button onClick={() => save.mutate()} loading={save.isPending}>Lưu</Button>
          </Group>
        </Stack>
      </Modal>
    </>
  );
}
