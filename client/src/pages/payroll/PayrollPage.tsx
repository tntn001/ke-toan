import { Alert, Badge, Button, Group, Modal, NumberInput, Stack, Switch, Table, Text, Tooltip } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { modals } from '@mantine/modals';
import { IconAlertTriangle, IconFileSpreadsheet } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { api, download } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { MoneyInput } from '../../components/Pickers';
import { ScreenHeader } from '../../components/ScreenHeader';
import { useSave } from '../../hooks/useSave';
import { fmtMoney } from '../../lib/format';

type RunRow = { id: string; year: number; month: number; standardDays: number; status: 'Draft' | 'Booked'; voucherId: string | null; employees: number; gross: number; netPay: number; pit: number; insurance: number };
type Line = {
  id: string; employeeCode: string; employeeName: string; contractType: string; pitMethod: string; baseSalary: number; workDays: number; taxableAllowance: number;
  nonTaxableAllowance: number; bonus: number; otherDeduction: number; dependents: number; salary: number; gross: number; insuranceBase: number;
  eeSocial: number; eeHealth: number; eeUnemployment: number; erSocial: number; erHealth: number; erUnemployment: number; erUnionFee: number;
  taxableIncome: number; familyDeduction: number; assessableIncome: number; pit: number; netPay: number; warnings: string | null;
};
type Run = Omit<RunRow, 'employees' | 'gross' | 'netPay' | 'pit' | 'insurance'> & { lines: Line[] };
type Edit = Pick<Line, 'id' | 'workDays' | 'bonus' | 'taxableAllowance' | 'nonTaxableAllowance' | 'otherDeduction'>;

export function PayrollPage() {
  const { id } = useParams();
  const nav = useNavigate();
  const { can } = useAuth();
  const { data: runs = [] } = useQuery({ queryKey: ['payroll'], queryFn: () => api<RunRow[]>('/api/payroll') });
  const { data: run } = useQuery({ queryKey: ['payroll', id], queryFn: () => api<Run>(`/api/payroll/${id}`), enabled: !!id });
  const [edits, setEdits] = useState<Record<string, Edit>>({});
  const [creating, setCreating] = useState(false);
  const now = new Date();
  const [newRun, setNewRun] = useState({ year: now.getFullYear(), month: now.getMonth() + 1, standardDays: 22 });
  const [booking, setBooking] = useState(false);
  const [book, setBook] = useState<{ postingDate: string | null; post: boolean }>({ postingDate: null, post: true });
  useEffect(() => { setEdits({}); }, [run]);

  const inv = [['payroll'], ['vouchers']];
  const create = useSave(() => api<Run>('/api/payroll', { method: 'POST', json: newRun }), { invalidate: inv, success: 'Đã lập bảng lương', onSuccess: (r) => { setCreating(false); nav(`/bang-luong/${r.id}`); } });
  const saveLines = useSave(() => api(`/api/payroll/${id}/lines`, { method: 'PUT', json: Object.values(edits) }), { invalidate: inv, success: 'Đã tính lại' });
  const refresh = useSave(() => api(`/api/payroll/${id}/refresh`, { method: 'POST' }), { invalidate: inv, success: 'Đã cập nhật theo hồ sơ và tham số mới nhất' });
  const doBook = useSave(() => api<{ id: string }>(`/api/payroll/${id}/book`, { method: 'POST', json: book }), { invalidate: inv, success: 'Đã hạch toán lương', onSuccess: () => setBooking(false) });
  const remove = useSave(() => api(`/api/payroll/${id}`, { method: 'DELETE' }), { invalidate: inv, success: 'Đã xóa', onSuccess: () => nav('/bang-luong') });

  const edit = (l: Line, patch: Partial<Edit>) => setEdits((e) => ({ ...e, [l.id]: { ...(e[l.id] ?? { id: l.id, workDays: l.workDays, bonus: l.bonus, taxableAllowance: l.taxableAllowance, nonTaxableAllowance: l.nonTaxableAllowance, otherDeduction: l.otherDeduction }), ...patch } }));
  const val = (l: Line, k: keyof Omit<Edit, 'id'>) => edits[l.id]?.[k] ?? l[k];
  const draft = run?.status === 'Draft';
  const editable = draft && can('payroll.edit');
  const sum = (k: keyof Line) => run?.lines.reduce((s, l) => s + (l[k] as number), 0) ?? 0;
  const dirty = Object.keys(edits).length > 0;

  return (
    <>
      <ScreenHeader title={run ? `Bảng lương tháng ${String(run.month).padStart(2, '0')}/${run.year}` : 'Bảng lương'} screenId="payroll" help="nhan-vien-luong"
        actions={<>
          {run && <Badge size="lg" variant="light" color={draft ? 'yellow' : 'green'}>{draft ? 'Chưa hạch toán' : 'Đã hạch toán'}</Badge>}
          {run && <Button variant="light" leftSection={<IconFileSpreadsheet size={16} />} onClick={() => void download(`/api/payroll/${id}/excel`, 'BangLuong.xlsx')}>Xuất Excel</Button>}
          {can('payroll.edit') && <Button variant={run ? 'default' : 'filled'} onClick={() => setCreating(true)}>Lập bảng lương</Button>}
        </>} />

      <Group gap="xs" mb="md">
        {runs.map((r) => (
          <Button key={r.id} size="compact-sm" variant={r.id === id ? 'filled' : 'light'} color={r.status === 'Booked' ? 'teal' : 'yellow'} component={Link} to={`/bang-luong/${r.id}`}>
            {String(r.month).padStart(2, '0')}/{r.year}
          </Button>
        ))}
        {runs.length === 0 && <Text c="dimmed">Chưa có bảng lương. Khai báo nhân viên trước, rồi bấm "Lập bảng lương".</Text>}
      </Group>

      {run && (
        <>
          <Table.ScrollContainer minWidth={1700}>
            <Table striped withTableBorder withColumnBorders verticalSpacing={4} fz="sm">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Nhân viên</Table.Th><Table.Th ta="right">Lương HĐ</Table.Th><Table.Th w={80}>Công</Table.Th><Table.Th ta="right">Lương theo công</Table.Th>
                  <Table.Th w={120}>PC chịu thuế</Table.Th><Table.Th w={120}>PC không chịu thuế</Table.Th><Table.Th w={120}>Thưởng</Table.Th>
                  <Table.Th ta="right">Tổng thu nhập</Table.Th><Table.Th ta="right">BH NLĐ</Table.Th><Table.Th ta="right">Giảm trừ GC</Table.Th>
                  <Table.Th ta="right">TN tính thuế</Table.Th><Table.Th ta="right">Thuế TNCN</Table.Th><Table.Th w={120}>Khấu trừ khác</Table.Th>
                  <Table.Th ta="right">Thực lĩnh</Table.Th><Table.Th ta="right">BH + KPCĐ công ty</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {run.lines.map((l) => (
                  <Table.Tr key={l.id}>
                    <Table.Td>
                      <Group gap={4} wrap="nowrap">
                        <div><Text size="sm" fw={500}>{l.employeeName}</Text><Text size="xs" c="dimmed">{l.employeeCode}{l.dependents ? ` · ${l.dependents} NPT` : ''}</Text></div>
                        {l.warnings && <Tooltip label={l.warnings} multiline w={300}><IconAlertTriangle size={16} color="orange" /></Tooltip>}
                      </Group>
                    </Table.Td>
                    <Table.Td ta="right">{fmtMoney(l.baseSalary)}</Table.Td>
                    <Table.Td><NumberInput size="xs" hideControls decimalScale={1} min={0} disabled={!editable} value={val(l, 'workDays')} onChange={(v) => edit(l, { workDays: Number(v) || 0 })} aria-label={`Công ${l.employeeCode}`} /></Table.Td>
                    <Table.Td ta="right">{fmtMoney(l.salary)}</Table.Td>
                    {(['taxableAllowance', 'nonTaxableAllowance', 'bonus'] as const).map((k) => (
                      <Table.Td key={k}><MoneyInput size="xs" disabled={!editable} value={val(l, k)} onChange={(v) => edit(l, { [k]: Number(v) || 0 })} styles={{ input: { textAlign: 'right' } }} /></Table.Td>
                    ))}
                    <Table.Td ta="right">{fmtMoney(l.gross)}</Table.Td>
                    <Table.Td ta="right">{fmtMoney(l.eeSocial + l.eeHealth + l.eeUnemployment)}</Table.Td>
                    <Table.Td ta="right">{fmtMoney(l.familyDeduction)}</Table.Td>
                    <Table.Td ta="right">{fmtMoney(l.assessableIncome)}</Table.Td>
                    <Table.Td ta="right">{fmtMoney(l.pit)}</Table.Td>
                    <Table.Td><MoneyInput size="xs" disabled={!editable} value={val(l, 'otherDeduction')} onChange={(v) => edit(l, { otherDeduction: Number(v) || 0 })} styles={{ input: { textAlign: 'right' } }} /></Table.Td>
                    <Table.Td ta="right" fw={700}>{fmtMoney(l.netPay)}</Table.Td>
                    <Table.Td ta="right">{fmtMoney(l.erSocial + l.erHealth + l.erUnemployment + l.erUnionFee)}</Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
              <Table.Tfoot>
                <Table.Tr fw={700}>
                  <Table.Td>Cộng {run.lines.length} người</Table.Td><Table.Td ta="right">{fmtMoney(sum('baseSalary'))}</Table.Td><Table.Td /><Table.Td ta="right">{fmtMoney(sum('salary'))}</Table.Td>
                  <Table.Td ta="right">{fmtMoney(sum('taxableAllowance'))}</Table.Td><Table.Td ta="right">{fmtMoney(sum('nonTaxableAllowance'))}</Table.Td><Table.Td ta="right">{fmtMoney(sum('bonus'))}</Table.Td>
                  <Table.Td ta="right">{fmtMoney(sum('gross'))}</Table.Td><Table.Td ta="right">{fmtMoney(sum('eeSocial') + sum('eeHealth') + sum('eeUnemployment'))}</Table.Td><Table.Td />
                  <Table.Td ta="right">{fmtMoney(sum('assessableIncome'))}</Table.Td><Table.Td ta="right">{fmtMoney(sum('pit'))}</Table.Td><Table.Td ta="right">{fmtMoney(sum('otherDeduction'))}</Table.Td>
                  <Table.Td ta="right">{fmtMoney(sum('netPay'))}</Table.Td><Table.Td ta="right">{fmtMoney(sum('erSocial') + sum('erHealth') + sum('erUnemployment') + sum('erUnionFee'))}</Table.Td>
                </Table.Tr>
              </Table.Tfoot>
            </Table>
          </Table.ScrollContainer>
          {dirty && <Alert mt="sm" color="yellow" variant="light">Có thay đổi chưa tính lại. Bấm "Lưu và tính lại".</Alert>}
          <Group justify="space-between" mt="md">
            <Group>
              {editable && <Button color="red" variant="subtle" onClick={() => modals.openConfirmModal({ title: 'Xóa bảng lương', children: <Text size="sm">Xóa bảng lương tháng này?</Text>, labels: { confirm: 'Xóa', cancel: 'Hủy' }, confirmProps: { color: 'red' }, onConfirm: () => remove.mutate() })}>Xóa</Button>}
              {run.voucherId && <Button variant="subtle" component={Link} to={`/chung-tu/${run.voucherId}`}>Xem chứng từ lương</Button>}
            </Group>
            <Group>
              {editable && <Button variant="default" onClick={() => refresh.mutate()} loading={refresh.isPending}>Cập nhật theo hồ sơ</Button>}
              {editable && <Button variant={dirty ? 'filled' : 'default'} onClick={() => saveLines.mutate()} loading={saveLines.isPending} disabled={!dirty}>Lưu và tính lại</Button>}
              {draft && can('accounting.edit') && <Button onClick={() => { setBook({ postingDate: null, post: true }); setBooking(true); }} disabled={dirty}>Hạch toán</Button>}
            </Group>
          </Group>
          <Text size="xs" c="dimmed" mt="xs">Lương theo công = lương HĐ × công / {run.standardDays}. BH NLĐ: BHXH 8%, BHYT 1,5%, BHTN 1% trên lương đóng BH (có trần). Tỷ lệ và mức giảm trừ lấy từ màn hình Tham số pháp lý theo ngày cuối tháng.</Text>
        </>
      )}

      <Modal opened={creating} onClose={() => setCreating(false)} title="Lập bảng lương">
        <Stack>
          <Group grow>
            <NumberInput label="Tháng" min={1} max={12} value={newRun.month} onChange={(v) => setNewRun({ ...newRun, month: Number(v) || 1 })} />
            <NumberInput label="Năm" min={2020} max={2100} value={newRun.year} onChange={(v) => setNewRun({ ...newRun, year: Number(v) || newRun.year })} />
            <NumberInput label="Ngày công chuẩn" min={1} max={31} decimalScale={1} value={newRun.standardDays} onChange={(v) => setNewRun({ ...newRun, standardDays: Number(v) || 22 })} />
          </Group>
          <Text size="sm" c="dimmed">Lấy tất cả nhân viên, CTV có hợp đồng trong tháng; ngày công mặc định bằng công chuẩn.</Text>
          <Group justify="flex-end"><Button onClick={() => create.mutate()} loading={create.isPending}>Lập</Button></Group>
        </Stack>
      </Modal>

      <Modal opened={booking} onClose={() => setBooking(false)} title="Hạch toán lương">
        <Stack>
          <Text size="sm">Lập chứng từ lương: Nợ TK chi phí / Có 334 (hoặc 3388); BH, KPCĐ công ty đóng vào chi phí; khấu trừ BH và thuế TNCN từ 334 sang 3383, 3384, 3386, 3335.</Text>
          <DatePickerInput label="Ngày hạch toán" placeholder="Ngày cuối tháng" valueFormat="DD/MM/YYYY" clearable value={book.postingDate} onChange={(v) => setBook({ ...book, postingDate: v })} />
          {can('accounting.post') && <Switch label="Ghi sổ luôn" checked={book.post} onChange={(e) => setBook({ ...book, post: e.currentTarget.checked })} />}
          <Group justify="flex-end"><Button onClick={() => doBook.mutate()} loading={doBook.isPending}>Lập chứng từ</Button></Group>
        </Stack>
      </Modal>
    </>
  );
}
