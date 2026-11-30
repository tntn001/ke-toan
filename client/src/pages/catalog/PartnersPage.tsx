import { Badge, Button, Checkbox, Group, Modal, SegmentedControl, SimpleGrid, Stack, Switch, Table, TextInput } from '@mantine/core';
import { useDisclosure } from '@mantine/hooks';
import { useMemo, useState } from 'react';
import { api } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { ScreenHeader } from '../../components/ScreenHeader';
import { usePartners, type Partner } from '../../hooks/catalog';
import { useSave } from '../../hooks/useSave';

const KINDS = [
  { value: 'Customer', label: 'Khách hàng', color: 'blue' },
  { value: 'Supplier', label: 'Nhà cung cấp', color: 'orange' },
  { value: 'Employee', label: 'Nhân viên', color: 'teal' },
  { value: 'Contractor', label: 'CTV / Freelancer', color: 'grape' },
  { value: 'Other', label: 'Khác', color: 'gray' },
];
const splitKinds = (k: string) => k.split(',').map((s) => s.trim()).filter((s) => s && s !== 'None');

type Form = Omit<Partner, 'id' | 'kinds'> & { kinds: string[] };
const empty: Form = { code: '', name: '', kinds: ['Customer'], isOrganization: true, taxCode: '', idNumber: '', address: '', email: '', phone: '', bankAccount: '', bankName: '', country: 'VN', isActive: true };

export function PartnersPage() {
  const { can } = useAuth();
  const { data = [] } = usePartners();
  const [q, setQ] = useState('');
  const [kind, setKind] = useState('all');
  const [opened, { open, close }] = useDisclosure(false);
  const [editing, setEditing] = useState<Partner | null>(null);
  const [form, setForm] = useState<Form>(empty);
  const editable = can('accounting.edit');
  const set = <K extends keyof Form>(k: K, v: Form[K]) => setForm((f) => ({ ...f, [k]: v }));

  const rows = useMemo(() => {
    const s = q.trim().toLowerCase();
    return data.filter((p) => (kind === 'all' || splitKinds(p.kinds).includes(kind))
      && (!s || p.code.toLowerCase().includes(s) || p.name.toLowerCase().includes(s) || (p.taxCode ?? '').includes(s)));
  }, [data, q, kind]);

  const save = useSave(async () => {
    const body = { ...form, kinds: form.kinds.length ? form.kinds.join(', ') : 'None' };
    if (editing) await api(`/api/partners/${editing.id}`, { method: 'PUT', json: body });
    else await api('/api/partners', { method: 'POST', json: body });
  }, { invalidate: [['partners']], onSuccess: close });
  const remove = useSave((id: string) => api(`/api/partners/${id}`, { method: 'DELETE' }), { invalidate: [['partners']], success: 'Đã xóa', onSuccess: close });

  const startNew = () => { setEditing(null); setForm({ ...empty, kinds: kind === 'all' ? ['Customer'] : [kind] }); open(); };
  const startEdit = (p: Partner) => {
    setEditing(p);
    setForm({ ...p, kinds: splitKinds(p.kinds), taxCode: p.taxCode ?? '', idNumber: p.idNumber ?? '', address: p.address ?? '', email: p.email ?? '', phone: p.phone ?? '', bankAccount: p.bankAccount ?? '', bankName: p.bankName ?? '', country: p.country ?? 'VN' });
    open();
  };

  return (
    <>
      <ScreenHeader title="Đối tượng" screenId="partners" help="doi-tuong" actions={editable && <Button onClick={startNew}>Thêm đối tượng</Button>} />
      <Group mb="md" wrap="wrap">
        <TextInput placeholder="Tìm mã, tên, MST" value={q} onChange={(e) => setQ(e.currentTarget.value)} w={260} />
        <SegmentedControl value={kind} onChange={setKind} data={[{ value: 'all', label: 'Tất cả' }, ...KINDS.map(({ value, label }) => ({ value, label }))]} />
      </Group>
      <Table.ScrollContainer minWidth={800}>
        <Table striped highlightOnHover>
          <Table.Thead>
            <Table.Tr><Table.Th>Mã</Table.Th><Table.Th>Tên</Table.Th><Table.Th>Loại</Table.Th><Table.Th>MST / CCCD</Table.Th><Table.Th>Điện thoại</Table.Th><Table.Th>Tài khoản NH</Table.Th><Table.Th /></Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {rows.map((p) => (
              <Table.Tr key={p.id} opacity={p.isActive ? 1 : 0.5}>
                <Table.Td>{p.code}</Table.Td>
                <Table.Td>{p.name}</Table.Td>
                <Table.Td><Group gap={4}>{splitKinds(p.kinds).map((k) => { const d = KINDS.find((x) => x.value === k); return <Badge key={k} size="xs" variant="light" color={d?.color}>{d?.label ?? k}</Badge>; })}</Group></Table.Td>
                <Table.Td>{p.taxCode ?? p.idNumber}</Table.Td>
                <Table.Td>{p.phone}</Table.Td>
                <Table.Td>{p.bankAccount}{p.bankName ? ` - ${p.bankName}` : ''}</Table.Td>
                <Table.Td>{editable && <Button size="compact-xs" variant="subtle" onClick={() => startEdit(p)}>Sửa</Button>}</Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      </Table.ScrollContainer>

      <Modal opened={opened} onClose={close} title={editing ? 'Sửa đối tượng' : 'Thêm đối tượng'} size="lg">
        <Stack>
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <TextInput label="Mã" value={form.code} required onChange={(e) => set('code', e.currentTarget.value)} />
            <SegmentedControl value={form.isOrganization ? 'org' : 'person'} onChange={(v) => set('isOrganization', v === 'org')} mt={24}
              data={[{ value: 'org', label: 'Tổ chức' }, { value: 'person', label: 'Cá nhân' }]} />
          </SimpleGrid>
          <TextInput label="Tên" value={form.name} required onChange={(e) => set('name', e.currentTarget.value)} />
          <Checkbox.Group label="Loại đối tượng" value={form.kinds} onChange={(v) => set('kinds', v)}>
            <Group mt={4}>{KINDS.map((k) => <Checkbox key={k.value} value={k.value} label={k.label} />)}</Group>
          </Checkbox.Group>
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <TextInput label="Mã số thuế" value={form.taxCode ?? ''} onChange={(e) => set('taxCode', e.currentTarget.value)} />
            {!form.isOrganization && <TextInput label="Số CCCD" value={form.idNumber ?? ''} onChange={(e) => set('idNumber', e.currentTarget.value)} />}
            <TextInput label="Điện thoại" value={form.phone ?? ''} onChange={(e) => set('phone', e.currentTarget.value)} />
            <TextInput label="Email" value={form.email ?? ''} onChange={(e) => set('email', e.currentTarget.value)} />
            <TextInput label="Số tài khoản" value={form.bankAccount ?? ''} onChange={(e) => set('bankAccount', e.currentTarget.value)} />
            <TextInput label="Ngân hàng" value={form.bankName ?? ''} onChange={(e) => set('bankName', e.currentTarget.value)} />
            <TextInput label="Quốc gia (mã 2 chữ)" value={form.country ?? 'VN'} maxLength={2} onChange={(e) => set('country', e.currentTarget.value)} />
          </SimpleGrid>
          <TextInput label="Địa chỉ" value={form.address ?? ''} onChange={(e) => set('address', e.currentTarget.value)} />
          {editing && <Switch label="Đang theo dõi" checked={form.isActive} onChange={(e) => set('isActive', e.currentTarget.checked)} />}
          <Group justify="space-between">
            {editing ? <Button color="red" variant="subtle" onClick={() => remove.mutate(editing.id)} loading={remove.isPending}>Xóa</Button> : <span />}
            <Button onClick={() => save.mutate()} loading={save.isPending}>Lưu</Button>
          </Group>
        </Stack>
      </Modal>
    </>
  );
}
