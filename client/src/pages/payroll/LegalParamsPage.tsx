import { Badge, Button, Group, Modal, NumberInput, Select, SimpleGrid, Stack, Switch, Table, Text, TextInput, Title } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { api } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { ScreenHeader } from '../../components/ScreenHeader';
import { useSave } from '../../hooks/useSave';
import { fmtDate, fmtNumber } from '../../lib/format';

type Param = { id: string; key: string; effectiveFrom: string; value: number; source: string; verified: boolean; note: string | null };
type BracketSet = { effectiveFrom: string; source: string; verified: boolean; levels: { level: number; upTo: number | null; rate: number }[] };

const PARAM_LABELS: Record<string, string> = {
  BASE_SALARY: 'Lương cơ sở / mức tham chiếu (đồng)', MIN_WAGE_R1: 'Lương tối thiểu vùng I (đồng)', MIN_WAGE_R2: 'Lương tối thiểu vùng II (đồng)',
  MIN_WAGE_R3: 'Lương tối thiểu vùng III (đồng)', MIN_WAGE_R4: 'Lương tối thiểu vùng IV (đồng)', INS_CAP_MULT: 'Trần BHXH, BHYT (lần lương cơ sở)',
  BHTN_CAP_MULT: 'Trần BHTN (lần lương tối thiểu vùng)', EE_BHXH: 'BHXH người lao động (%)', EE_BHYT: 'BHYT người lao động (%)', EE_BHTN: 'BHTN người lao động (%)',
  ER_BHXH: 'BHXH công ty (%)', ER_BHYT: 'BHYT công ty (%)', ER_BHTN: 'BHTN công ty (%)', ER_KPCD: 'Kinh phí công đoàn (%)',
  INS_SKIP_UNPAID_DAYS: 'Nghỉ không lương từ (ngày) thì không đóng BH tháng đó', PIT_DEDUCT_SELF: 'Giảm trừ bản thân (đồng/tháng)',
  PIT_DEDUCT_DEP: 'Giảm trừ mỗi người phụ thuộc (đồng/tháng)', PIT_FLAT_RATE: 'Thuế suất khấu trừ cố định (%)', PIT_FLAT_THRESHOLD: 'Ngưỡng khấu trừ cố định (đồng/lần)',
};

export function LegalParamsPage() {
  const { can } = useAuth();
  const { data } = useQuery({ queryKey: ['legal-params'], queryFn: () => api<{ parameters: Param[]; brackets: BracketSet[] }>('/api/legal-params') });
  const [editing, setEditing] = useState<Partial<Param> | null>(null);
  const editable = can('settings.manage');
  const save = useSave(() => editing?.id
    ? api(`/api/legal-params/${editing.id}`, { method: 'PUT', json: editing })
    : api('/api/legal-params', { method: 'POST', json: editing }), { invalidate: [['legal-params']], onSuccess: () => setEditing(null) });
  const remove = useSave((id: string) => api(`/api/legal-params/${id}`, { method: 'DELETE' }), { invalidate: [['legal-params']], success: 'Đã xóa', onSuccess: () => setEditing(null) });
  const today = new Date().toISOString().slice(0, 10);
  // Dòng đang áp dụng hôm nay cho mỗi tham số.
  const current = new Set(Object.values((data?.parameters ?? []).filter((p) => p.effectiveFrom <= today)
    .reduce<Record<string, Param>>((m, p) => (!m[p.key] || m[p.key].effectiveFrom < p.effectiveFrom ? { ...m, [p.key]: p } : m), {})).map((p) => p.id));

  return (
    <>
      <ScreenHeader title="Tham số pháp lý" screenId="legal-params" help="nhan-vien-luong"
        actions={editable && <Button onClick={() => setEditing({ key: 'BASE_SALARY', effectiveFrom: today, value: 0, source: '', verified: false })}>Thêm giá trị mới</Button>} />
      <Text size="sm" mb="md">Khi văn bản mới thay đổi một mức, <b>thêm giá trị mới với ngày hiệu lực</b> thay vì sửa dòng cũ, để bảng lương các tháng trước vẫn tính đúng. Dòng <Badge size="xs" color="orange" variant="light">Chưa kiểm chứng</Badge> lấy từ nguồn thứ cấp, cần đối chiếu văn bản gốc.</Text>
      <Table.ScrollContainer minWidth={900}>
        <Table striped withTableBorder>
          <Table.Thead><Table.Tr><Table.Th>Tham số</Table.Th><Table.Th>Hiệu lực từ</Table.Th><Table.Th ta="right">Giá trị</Table.Th><Table.Th>Căn cứ</Table.Th><Table.Th /></Table.Tr></Table.Thead>
          <Table.Tbody>
            {data?.parameters.map((p) => (
              <Table.Tr key={p.id} opacity={current.has(p.id) || p.effectiveFrom > today ? 1 : 0.55}>
                <Table.Td>{PARAM_LABELS[p.key] ?? p.key}{current.has(p.id) && <Badge ml={6} size="xs" variant="light">Đang áp dụng</Badge>}{p.effectiveFrom > today && <Badge ml={6} size="xs" color="blue" variant="light">Sắp áp dụng</Badge>}</Table.Td>
                <Table.Td>{fmtDate(p.effectiveFrom)}</Table.Td>
                <Table.Td ta="right">{fmtNumber(p.value)}</Table.Td>
                <Table.Td><Text size="sm">{p.source}</Text>{!p.verified && <Badge size="xs" color="orange" variant="light">Chưa kiểm chứng</Badge>}{p.note && <Text size="xs" c="dimmed">{p.note}</Text>}</Table.Td>
                <Table.Td>{editable && <Button size="compact-xs" variant="subtle" onClick={() => setEditing(p)}>Sửa</Button>}</Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      </Table.ScrollContainer>

      <Title order={4} mt="xl" mb="sm">Biểu thuế TNCN lũy tiến (theo tháng)</Title>
      <SimpleGrid cols={{ base: 1, md: 2 }}>
        {data?.brackets.map((b) => (
          <div key={b.effectiveFrom}>
            <Text fw={600}>Từ {fmtDate(b.effectiveFrom)} {!b.verified && <Badge size="xs" color="orange" variant="light">Chưa kiểm chứng</Badge>}</Text>
            <Text size="xs" c="dimmed" mb={4}>{b.source}</Text>
            <Table withTableBorder fz="sm">
              <Table.Thead><Table.Tr><Table.Th>Bậc</Table.Th><Table.Th>Thu nhập tính thuế/tháng</Table.Th><Table.Th ta="right">Thuế suất</Table.Th></Table.Tr></Table.Thead>
              <Table.Tbody>
                {b.levels.map((l, i) => (
                  <Table.Tr key={l.level}><Table.Td>{l.level}</Table.Td>
                    <Table.Td>{l.upTo === null ? `Trên ${fmtNumber(b.levels[i - 1]?.upTo)}` : i === 0 ? `Đến ${fmtNumber(l.upTo)}` : `Trên ${fmtNumber(b.levels[i - 1].upTo)} đến ${fmtNumber(l.upTo)}`}</Table.Td>
                    <Table.Td ta="right">{l.rate}%</Table.Td></Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </div>
        ))}
      </SimpleGrid>

      <Modal opened={!!editing} onClose={() => setEditing(null)} title={editing?.id ? 'Sửa tham số' : 'Thêm giá trị mới'}>
        {editing && (
          <Stack>
            <Select label="Tham số" disabled={!!editing.id} data={Object.entries(PARAM_LABELS).map(([value, label]) => ({ value, label }))} value={editing.key ?? null} onChange={(v) => setEditing({ ...editing, key: v ?? undefined })} />
            <DatePickerInput label="Hiệu lực từ" valueFormat="DD/MM/YYYY" value={editing.effectiveFrom ?? null} onChange={(v) => setEditing({ ...editing, effectiveFrom: v ?? undefined })} />
            <NumberInput label="Giá trị" thousandSeparator="." decimalSeparator="," decimalScale={4} value={editing.value ?? 0} onChange={(v) => setEditing({ ...editing, value: Number(v) || 0 })} />
            <TextInput label="Văn bản căn cứ" required value={editing.source ?? ''} onChange={(e) => setEditing({ ...editing, source: e.currentTarget.value })} />
            <TextInput label="Ghi chú" value={editing.note ?? ''} onChange={(e) => setEditing({ ...editing, note: e.currentTarget.value })} />
            <Switch label="Đã đối chiếu văn bản gốc" checked={!!editing.verified} onChange={(e) => setEditing({ ...editing, verified: e.currentTarget.checked })} />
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
