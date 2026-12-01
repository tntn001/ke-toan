import { Badge, Button, Group, Modal, NumberInput, SegmentedControl, Select, SimpleGrid, Stack, Switch, Table, Text, TextInput, Textarea } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { AccountSelect, MoneyInput, ProjectSelect } from '../../components/Pickers';
import { ScreenHeader } from '../../components/ScreenHeader';
import { useSave } from '../../hooks/useSave';
import { fmtDate, fmtMoney, isoDate } from '../../lib/format';

type Asset = {
  id: string; code: string; name: string; kind: 'FixedAsset' | 'Prepaid'; cost: number; startDate: string; months: number; openingAccumulated: number; openingMonthsUsed: number;
  assetAccount: string; accumulatedAccount: string | null; expenseAccount: string; projectId: string | null; status: 'Active' | 'Disposed'; disposedDate: string | null; note: string | null;
};
type Row = { asset: Asset; accumulated: number; remaining: number; lastPeriod: number | null; monthly: number };
type Preview = { assetId: string; code: string; name: string; debitAccount: string; creditAccount: string; amount: number; remaining: number };

const empty = (kind: Asset['kind']): Omit<Asset, 'id'> => ({
  code: '', name: '', kind, cost: 0, startDate: isoDate(new Date())!, months: kind === 'FixedAsset' ? 36 : 12, openingAccumulated: 0, openingMonthsUsed: 0,
  assetAccount: kind === 'FixedAsset' ? '211' : '242', accumulatedAccount: kind === 'FixedAsset' ? '2141' : null, expenseAccount: kind === 'FixedAsset' ? '6424' : '6423',
  projectId: null, status: 'Active', disposedDate: null, note: '',
});

export function AssetsPage() {
  const { can } = useAuth();
  const nav = useNavigate();
  const [kind, setKind] = useState<'all' | Asset['kind']>('all');
  const { data = [] } = useQuery({ queryKey: ['assets'], queryFn: () => api<Row[]>('/api/assets') });
  const [editing, setEditing] = useState<(Omit<Asset, 'id'> & { id?: string }) | null>(null);
  const now = new Date();
  const [run, setRun] = useState<{ year: number; month: number; post: boolean } | null>(null);
  const { data: preview } = useQuery({ queryKey: ['depr-preview', run?.year, run?.month], queryFn: () => api<Preview[]>(`/api/assets/depreciation/${run!.year}/${run!.month}`), enabled: !!run });
  const editable = can('accounting.edit');

  const save = useSave(() => editing!.id ? api(`/api/assets/${editing!.id}`, { method: 'PUT', json: editing }) : api('/api/assets', { method: 'POST', json: editing }),
    { invalidate: [['assets']], onSuccess: () => setEditing(null) });
  const remove = useSave((id: string) => api(`/api/assets/${id}`, { method: 'DELETE' }), { invalidate: [['assets']], success: 'Đã xóa', onSuccess: () => setEditing(null) });
  const doRun = useSave(() => api<{ id: string }>('/api/assets/depreciation', { method: 'POST', json: run }),
    { invalidate: [['assets'], ['vouchers'], ['depr-preview']], success: 'Đã lập chứng từ khấu hao', onSuccess: (v) => { setRun(null); nav(`/chung-tu/${v.id}`); } });

  const rows = data.filter((r) => kind === 'all' || r.asset.kind === kind);
  const set = <K extends keyof Asset>(k: K, v: Asset[K]) => setEditing((e) => (e ? { ...e, [k]: v } : e));
  const fa = editing?.kind === 'FixedAsset';

  return (
    <>
      <ScreenHeader title="Tài sản cố định, chi phí chờ phân bổ" screenId="assets" help="tai-san"
        actions={editable && <>
          <Button variant="light" onClick={() => setRun({ year: now.getFullYear(), month: now.getMonth() + 1, post: true })}>Trích khấu hao, phân bổ</Button>
          <Button onClick={() => setEditing(empty('FixedAsset'))}>Thêm TSCĐ</Button>
          <Button variant="default" onClick={() => setEditing(empty('Prepaid'))}>Thêm CCDC / chi phí trả trước</Button>
        </>} />
      <SegmentedControl mb="md" value={kind} onChange={(v) => setKind(v as typeof kind)}
        data={[{ value: 'all', label: 'Tất cả' }, { value: 'FixedAsset', label: 'Tài sản cố định' }, { value: 'Prepaid', label: 'CCDC, chi phí trả trước' }]} />
      <Table.ScrollContainer minWidth={1000}>
        <Table striped highlightOnHover>
          <Table.Thead><Table.Tr><Table.Th>Mã</Table.Th><Table.Th>Tên</Table.Th><Table.Th>Bắt đầu</Table.Th><Table.Th ta="right">Số tháng</Table.Th>
            <Table.Th ta="right">Nguyên giá</Table.Th><Table.Th ta="right">Hàng tháng</Table.Th><Table.Th ta="right">Đã trích</Table.Th><Table.Th ta="right">Còn lại</Table.Th><Table.Th>Kỳ cuối đã trích</Table.Th><Table.Th /></Table.Tr></Table.Thead>
          <Table.Tbody>
            {rows.map(({ asset: a, accumulated, remaining, lastPeriod, monthly }) => (
              <Table.Tr key={a.id} opacity={a.status === 'Disposed' ? 0.5 : 1}>
                <Table.Td>{a.code}</Table.Td>
                <Table.Td>{a.name} <Badge size="xs" variant="light" color={a.kind === 'FixedAsset' ? 'blue' : 'grape'}>{a.kind === 'FixedAsset' ? `TSCĐ ${a.assetAccount}` : 'TK 242'}</Badge>
                  {a.status === 'Disposed' && <Badge size="xs" color="gray" ml={4}>Đã ghi giảm</Badge>}</Table.Td>
                <Table.Td>{fmtDate(a.startDate)}</Table.Td><Table.Td ta="right">{a.months}</Table.Td>
                <Table.Td ta="right">{fmtMoney(a.cost)}</Table.Td><Table.Td ta="right">{fmtMoney(monthly)}</Table.Td>
                <Table.Td ta="right">{fmtMoney(accumulated)}</Table.Td><Table.Td ta="right">{fmtMoney(remaining)}</Table.Td>
                <Table.Td>{lastPeriod ? `${String(lastPeriod % 100).padStart(2, '0')}/${Math.floor(lastPeriod / 100)}` : ''}</Table.Td>
                <Table.Td>{editable && <Button size="compact-xs" variant="subtle" onClick={() => setEditing({ ...a, note: a.note ?? '' })}>Sửa</Button>}</Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      </Table.ScrollContainer>
      {rows.length === 0 && <Text c="dimmed" ta="center" py="lg">Chưa có tài sản.</Text>}

      <Modal opened={!!editing} onClose={() => setEditing(null)} size="lg" title={editing?.id ? `Sửa ${editing.code}` : fa ? 'Thêm tài sản cố định' : 'Thêm CCDC / chi phí trả trước'}>
        {editing && (
          <Stack>
            <SimpleGrid cols={{ base: 1, sm: 2 }}>
              <TextInput label="Mã" required value={editing.code} onChange={(e) => set('code', e.currentTarget.value)} />
              <MoneyInput label={fa ? 'Nguyên giá' : 'Tổng chi phí phân bổ'} required value={editing.cost} onChange={(v) => set('cost', Number(v) || 0)} />
            </SimpleGrid>
            <TextInput label="Tên" required value={editing.name} onChange={(e) => set('name', e.currentTarget.value)} />
            <SimpleGrid cols={{ base: 1, sm: 2 }}>
              <DatePickerInput label="Tháng bắt đầu khấu hao / phân bổ" valueFormat="DD/MM/YYYY" value={editing.startDate} onChange={(v) => v && set('startDate', v)} />
              <NumberInput label="Số tháng" min={1} max={600} value={editing.months} onChange={(v) => set('months', Number(v) || 1)} />
              <MoneyInput label="Đã trích trước khi dùng phần mềm" value={editing.openingAccumulated} onChange={(v) => set('openingAccumulated', Number(v) || 0)} />
              <NumberInput label="Số tháng đã trích trước đó" min={0} value={editing.openingMonthsUsed} onChange={(v) => set('openingMonthsUsed', Number(v) || 0)} />
              <AccountSelect label={fa ? 'TK nguyên giá' : 'TK chi phí chờ phân bổ'} value={editing.assetAccount} onChange={(v) => v && set('assetAccount', v)} />
              {fa && <AccountSelect label="TK hao mòn" value={editing.accumulatedAccount} onChange={(v) => set('accumulatedAccount', v)} />}
              <AccountSelect label="TK chi phí" value={editing.expenseAccount} onChange={(v) => v && set('expenseAccount', v)} description="6424 khấu hao QLDN, 6274 khấu hao SX, 6423 đồ dùng VP" />
              <ProjectSelect label="Dự án" value={editing.projectId} onChange={(v) => set('projectId', v)} />
            </SimpleGrid>
            {editing.id && (
              <Group grow>
                <Switch mt={28} label="Đã ghi giảm (thanh lý, nhượng bán)" checked={editing.status === 'Disposed'} onChange={(e) => set('status', e.currentTarget.checked ? 'Disposed' : 'Active')} />
                {editing.status === 'Disposed' && <DatePickerInput label="Ngày ghi giảm" valueFormat="DD/MM/YYYY" value={editing.disposedDate} onChange={(v) => set('disposedDate', v)} />}
              </Group>
            )}
            {fa && <Text size="xs" c="dimmed">Tài sản ghi tăng bằng chứng từ mua (Nợ 211/213, Nợ 1332 / Có 331, 112). Màn hình này chỉ theo dõi khấu hao.</Text>}
            <Textarea label="Ghi chú" value={editing.note ?? ''} autosize minRows={1} onChange={(e) => set('note', e.currentTarget.value)} />
            <Group justify="space-between">
              {editing.id ? <Button color="red" variant="subtle" onClick={() => remove.mutate(editing.id!)}>Xóa</Button> : <span />}
              <Button onClick={() => save.mutate()} loading={save.isPending}>Lưu</Button>
            </Group>
          </Stack>
        )}
      </Modal>

      <Modal opened={!!run} onClose={() => setRun(null)} size="xl" title="Trích khấu hao TSCĐ, phân bổ chi phí">
        {run && (
          <Stack>
            <Group>
              <NumberInput label="Tháng" min={1} max={12} w={100} value={run.month} onChange={(v) => setRun({ ...run, month: Number(v) || 1 })} />
              <NumberInput label="Năm" w={120} value={run.year} onChange={(v) => setRun({ ...run, year: Number(v) || run.year })} />
              <Select label="Ghi sổ" w={160} value={run.post ? 'y' : 'n'} onChange={(v) => setRun({ ...run, post: v === 'y' })} data={[{ value: 'y', label: 'Ghi sổ luôn' }, { value: 'n', label: 'Lưu nháp' }]} allowDeselect={false} />
            </Group>
            <Table withTableBorder fz="sm">
              <Table.Thead><Table.Tr><Table.Th>Tài sản</Table.Th><Table.Th>Nợ</Table.Th><Table.Th>Có</Table.Th><Table.Th ta="right">Số tiền</Table.Th><Table.Th ta="right">Còn lại sau trích</Table.Th></Table.Tr></Table.Thead>
              <Table.Tbody>{preview?.map((p) => <Table.Tr key={p.assetId}><Table.Td>{p.code} {p.name}</Table.Td><Table.Td>{p.debitAccount}</Table.Td><Table.Td>{p.creditAccount}</Table.Td><Table.Td ta="right">{fmtMoney(p.amount)}</Table.Td><Table.Td ta="right">{fmtMoney(p.remaining)}</Table.Td></Table.Tr>)}</Table.Tbody>
              <Table.Tfoot><Table.Tr fw={700}><Table.Td colSpan={3}>Cộng</Table.Td><Table.Td ta="right">{fmtMoney(preview?.reduce((s, p) => s + p.amount, 0))}</Table.Td><Table.Td /></Table.Tr></Table.Tfoot>
            </Table>
            {preview?.length === 0 && <Text c="dimmed">Không có tài sản cần trích tháng này (hoặc đã trích).</Text>}
            <Group justify="flex-end"><Button disabled={!preview?.length} onClick={() => doRun.mutate()} loading={doRun.isPending}>Lập chứng từ khấu hao</Button></Group>
          </Stack>
        )}
      </Modal>
    </>
  );
}
