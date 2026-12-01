import { Anchor, Badge, Button, Checkbox, Group, Modal, SegmentedControl, SimpleGrid, Stack, Table, Text, TextInput, Textarea, Title } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { IconExternalLink, IconSearch } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { api } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { ScreenHeader } from '../../components/ScreenHeader';
import { useSave } from '../../hooks/useSave';
import { fmtDate } from '../../lib/format';

type Doc = { id: string; number: string; title: string; field: string; effectiveFrom: string | null; effectiveTo: string | null; url: string | null; note: string | null; verified: boolean; status: 'InForce' | 'Upcoming' | 'Expired' };
type Form = Omit<Doc, 'id' | 'status'> & { id?: string };

const STATUS = { InForce: { label: 'Đang hiệu lực', color: 'green' }, Upcoming: { label: 'Sắp hiệu lực', color: 'blue' }, Expired: { label: 'Hết hiệu lực', color: 'gray' } } as const;
const searchUrl = (d: Doc) => `https://www.google.com/search?q=${encodeURIComponent(`${d.number} ${d.title}`)}`;

export function LegalDocumentsPage() {
  const { can } = useAuth();
  const { data = [] } = useQuery({ queryKey: ['legal-documents'], queryFn: () => api<Doc[]>('/api/legal-documents') });
  const [status, setStatus] = useState<'current' | 'all'>('current');
  const [q, setQ] = useState('');
  const [editing, setEditing] = useState<Form | null>(null);
  const editable = can('settings.manage');
  const save = useSave(() => editing!.id ? api(`/api/legal-documents/${editing!.id}`, { method: 'PUT', json: editing }) : api('/api/legal-documents', { method: 'POST', json: editing }),
    { invalidate: [['legal-documents']], onSuccess: () => setEditing(null) });
  const remove = useSave((id: string) => api(`/api/legal-documents/${id}`, { method: 'DELETE' }), { invalidate: [['legal-documents']], success: 'Đã xóa', onSuccess: () => setEditing(null) });

  const term = q.trim().toLowerCase();
  const rows = data.filter((d) => (status === 'all' || d.status !== 'Expired') && (!term || `${d.number} ${d.title} ${d.note ?? ''}`.toLowerCase().includes(term)));
  const fields = [...new Set(rows.map((d) => d.field))];
  const set = <K extends keyof Form>(k: K, v: Form[K]) => setEditing((e) => (e ? { ...e, [k]: v } : e));

  return (
    <>
      <ScreenHeader title="Văn bản pháp luật" screenId="legal-documents" help="van-ban-phap-luat"
        actions={editable && <Button onClick={() => setEditing({ number: '', title: '', field: '', effectiveFrom: null, effectiveTo: null, url: '', note: '', verified: false })}>Thêm văn bản</Button>} />
      <Text size="sm" c="dimmed" mb="md">
        Danh mục tra cứu các văn bản liên quan đến kế toán, thuế, lao động của công ty. Văn bản chưa có đường dẫn sẽ mở trang tìm kiếm.
        Dòng có nhãn "Chưa kiểm chứng" là số hiệu hoặc ngày hiệu lực chưa được đối chiếu với văn bản gốc.
      </Text>
      <Group mb="md">
        <SegmentedControl value={status} onChange={(v) => setStatus(v as typeof status)} data={[{ value: 'current', label: 'Đang và sắp hiệu lực' }, { value: 'all', label: 'Tất cả' }]} />
        <TextInput placeholder="Tìm số hiệu, tên văn bản" leftSection={<IconSearch size={16} />} value={q} onChange={(e) => setQ(e.currentTarget.value)} w={300} />
      </Group>
      {fields.map((f) => (
        <Stack key={f} gap={4} mb="lg">
          <Title order={5}>{f}</Title>
          <Table.ScrollContainer minWidth={800}>
            <Table striped>
              <Table.Thead><Table.Tr><Table.Th w={170}>Số hiệu</Table.Th><Table.Th>Tên văn bản</Table.Th><Table.Th w={120}>Hiệu lực từ</Table.Th><Table.Th w={140}>Trạng thái</Table.Th><Table.Th w={110} /></Table.Tr></Table.Thead>
              <Table.Tbody>
                {rows.filter((d) => d.field === f).map((d) => (
                  <Table.Tr key={d.id}>
                    <Table.Td><Anchor href={d.url ?? searchUrl(d)} target="_blank" rel="noreferrer">{d.number} <IconExternalLink size={12} /></Anchor></Table.Td>
                    <Table.Td>{d.title}{d.note && <Text size="xs" c="dimmed">{d.note}</Text>}</Table.Td>
                    <Table.Td>{fmtDate(d.effectiveFrom)}{d.effectiveTo && <Text size="xs" c="dimmed">đến {fmtDate(d.effectiveTo)}</Text>}</Table.Td>
                    <Table.Td><Badge variant="light" color={STATUS[d.status].color}>{STATUS[d.status].label}</Badge>
                      {!d.verified && <Badge variant="outline" color="yellow" size="xs" mt={4}>Chưa kiểm chứng</Badge>}</Table.Td>
                    <Table.Td>
                      {editable && <Button size="compact-xs" variant="subtle" onClick={() => setEditing({ ...d, url: d.url ?? '', note: d.note ?? '' })}>Sửa</Button>}
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        </Stack>
      ))}
      {rows.length === 0 && <Text c="dimmed" ta="center" py="lg">Không có văn bản phù hợp.</Text>}

      <Modal opened={!!editing} onClose={() => setEditing(null)} size="lg" title={editing?.id ? `Sửa ${editing.number}` : 'Thêm văn bản'}>
        {editing && (
          <Stack>
            <SimpleGrid cols={{ base: 1, sm: 2 }}>
              <TextInput label="Số hiệu" required value={editing.number} onChange={(e) => set('number', e.currentTarget.value)} placeholder="48/2024/QH15" />
              <TextInput label="Lĩnh vực" required value={editing.field} onChange={(e) => set('field', e.currentTarget.value)} placeholder="Thuế GTGT" />
            </SimpleGrid>
            <TextInput label="Tên văn bản" required value={editing.title} onChange={(e) => set('title', e.currentTarget.value)} />
            <SimpleGrid cols={{ base: 1, sm: 2 }}>
              <DatePickerInput label="Hiệu lực từ" valueFormat="DD/MM/YYYY" clearable value={editing.effectiveFrom} onChange={(v) => set('effectiveFrom', v)} />
              <DatePickerInput label="Hết hiệu lực từ" valueFormat="DD/MM/YYYY" clearable value={editing.effectiveTo} onChange={(v) => set('effectiveTo', v)} />
            </SimpleGrid>
            <TextInput label="Đường dẫn" value={editing.url ?? ''} onChange={(e) => set('url', e.currentTarget.value)} placeholder="https://..." />
            <Textarea label="Ghi chú" autosize minRows={1} value={editing.note ?? ''} onChange={(e) => set('note', e.currentTarget.value)} />
            <Checkbox label="Đã đối chiếu với văn bản gốc" checked={editing.verified} onChange={(e) => set('verified', e.currentTarget.checked)} />
            <Group justify="space-between">
              {editing.id ? <Button color="red" variant="subtle" onClick={() => remove.mutate(editing.id!)}>Xóa</Button> : <span />}
              <Button onClick={() => save.mutate()} loading={save.isPending}>Lưu</Button>
            </Group>
          </Stack>
        )}
      </Modal>
    </>
  );
}
