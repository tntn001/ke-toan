import { Badge, Button, Group, Modal, NumberInput, Select, SimpleGrid, Stack, Switch, Table, Text, TextInput, Textarea } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useDisclosure } from '@mantine/hooks';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { api } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { AccountSelect, MoneyInput, ProjectSelect } from '../../components/Pickers';
import { ScreenHeader } from '../../components/ScreenHeader';
import { useSave } from '../../hooks/useSave';
import { fmtDate, fmtMoney, isoDate } from '../../lib/format';
import { CONTRACT_TYPES, PIT_METHODS, contractLabel } from './labels';

type Employee = {
  id: string; code: string; fullName: string; idNumber: string | null; socialInsuranceNo: string | null; birthDate: string | null; email: string | null; phone: string | null;
  bankAccount: string | null; bankName: string | null; position: string | null; contractType: string; contractNo: string | null; startDate: string; endDate: string | null;
  baseSalary: number; insuranceSalary: number | null; taxableAllowance: number; nonTaxableAllowance: number; dependents: number; socialInsurance: boolean;
  unemployment: boolean | null; pitMethod: string; expenseAccount: string; payableAccount: string; projectId: string | null; isActive: boolean; note: string | null;
};
type Row = { employee: Employee; unemploymentApplies: boolean };
type Form = Omit<Employee, 'id' | 'baseSalary' | 'insuranceSalary' | 'taxableAllowance' | 'nonTaxableAllowance'> & {
  baseSalary: number | string; insuranceSalary: number | string | null; taxableAllowance: number | string; nonTaxableAllowance: number | string; bhtn: string;
};
const empty: Form = {
  code: '', fullName: '', idNumber: '', socialInsuranceNo: '', birthDate: null, email: '', phone: '', bankAccount: '', bankName: 'MBBank', position: '',
  contractType: 'Indefinite', contractNo: '', startDate: isoDate(new Date())!, endDate: null, baseSalary: '', insuranceSalary: '', taxableAllowance: 0,
  nonTaxableAllowance: 0, dependents: 0, socialInsurance: true, unemployment: null, bhtn: 'auto', pitMethod: 'Progressive', expenseAccount: '6421',
  payableAccount: '334', projectId: null, isActive: true, note: '',
};

export function EmployeesPage() {
  const { can } = useAuth();
  const { data = [] } = useQuery({ queryKey: ['employees'], queryFn: () => api<Row[]>('/api/employees') });
  const [opened, { open, close }] = useDisclosure(false);
  const [editing, setEditing] = useState<Employee | null>(null);
  const [f, setF] = useState<Form>(empty);
  const set = <K extends keyof Form>(k: K, v: Form[K]) => setF((x) => ({ ...x, [k]: v }));
  const editable = can('payroll.edit');

  const save = useSave(async () => {
    const n = (v: number | string | null) => (v === '' || v === null ? 0 : Number(v));
    const body = {
      ...f, baseSalary: n(f.baseSalary), insuranceSalary: f.insuranceSalary === '' || f.insuranceSalary === null ? null : Number(f.insuranceSalary),
      taxableAllowance: n(f.taxableAllowance), nonTaxableAllowance: n(f.nonTaxableAllowance), unemployment: f.bhtn === 'auto' ? null : f.bhtn === 'yes',
      idNumber: f.idNumber || null, endDate: f.endDate || null,
    };
    if (editing) await api(`/api/employees/${editing.id}`, { method: 'PUT', json: body });
    else await api('/api/employees', { method: 'POST', json: body });
  }, { invalidate: [['employees'], ['partners']], onSuccess: close });
  const remove = useSave((id: string) => api(`/api/employees/${id}`, { method: 'DELETE' }), { invalidate: [['employees']], success: 'Đã xóa', onSuccess: close });

  const onContract = (v: string) => setF((x) => ({
    ...x, contractType: v,
    // Mặc định theo loại hợp đồng; vẫn sửa được từng người.
    pitMethod: v === 'Service' || v === 'Probation' ? 'Flat' : 'Progressive',
    payableAccount: v === 'Service' ? '3388' : '334',
    expenseAccount: x.expenseAccount,
  }));
  const startNew = () => { setEditing(null); setF(empty); open(); };
  const startEdit = (e: Employee) => {
    setEditing(e);
    setF({ ...e, insuranceSalary: e.insuranceSalary ?? '', bhtn: e.unemployment === null ? 'auto' : e.unemployment ? 'yes' : 'no', note: e.note ?? '' });
    open();
  };

  return (
    <>
      <ScreenHeader title="Nhân viên, cộng tác viên" screenId="employees" help="nhan-vien-luong" actions={editable && <Button onClick={startNew}>Thêm người</Button>} />
      <Table.ScrollContainer minWidth={1000}>
        <Table striped highlightOnHover>
          <Table.Thead>
            <Table.Tr><Table.Th>Mã</Table.Th><Table.Th>Họ tên</Table.Th><Table.Th>Hợp đồng</Table.Th><Table.Th>Thời hạn</Table.Th><Table.Th ta="right">Lương / thù lao</Table.Th>
              <Table.Th>Bảo hiểm</Table.Th><Table.Th>Thuế TNCN</Table.Th><Table.Th /></Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {data.map(({ employee: e, unemploymentApplies }) => (
              <Table.Tr key={e.id} opacity={e.isActive ? 1 : 0.5}>
                <Table.Td>{e.code}</Table.Td><Table.Td>{e.fullName}<Text size="xs" c="dimmed">{e.position}</Text></Table.Td>
                <Table.Td>{contractLabel(e.contractType)}</Table.Td>
                <Table.Td>{fmtDate(e.startDate)}{e.endDate ? ` – ${fmtDate(e.endDate)}` : ''}</Table.Td>
                <Table.Td ta="right">{fmtMoney(e.baseSalary)}</Table.Td>
                <Table.Td><Group gap={4}>
                  {e.socialInsurance ? <Badge size="xs" variant="light">BHXH, BHYT</Badge> : <Badge size="xs" color="gray" variant="light">Không BH</Badge>}
                  {unemploymentApplies && <Badge size="xs" variant="light" color="grape">BHTN</Badge>}
                </Group></Table.Td>
                <Table.Td>{PIT_METHODS.find((p) => p.value === e.pitMethod)?.label}{e.pitMethod === 'Progressive' && e.dependents > 0 ? ` · ${e.dependents} NPT` : ''}</Table.Td>
                <Table.Td>{editable && <Button size="compact-xs" variant="subtle" onClick={() => startEdit(e)}>Sửa</Button>}</Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      </Table.ScrollContainer>
      {data.length === 0 && <Text c="dimmed" ta="center" py="lg">Chưa có nhân viên. Bấm "Thêm người" để khai báo.</Text>}

      <Modal opened={opened} onClose={close} title={editing ? `Sửa ${editing.fullName}` : 'Thêm nhân viên / CTV'} size="xl">
        <Stack>
          <SimpleGrid cols={{ base: 1, sm: 3 }}>
            <TextInput label="Mã" required value={f.code} onChange={(e) => set('code', e.currentTarget.value)} />
            <TextInput label="Họ tên" required value={f.fullName} onChange={(e) => set('fullName', e.currentTarget.value)} />
            <TextInput label="Chức danh" value={f.position ?? ''} onChange={(e) => set('position', e.currentTarget.value)} />
            <TextInput label="Số CCCD (MST cá nhân)" value={f.idNumber ?? ''} maxLength={12} onChange={(e) => set('idNumber', e.currentTarget.value)} />
            <TextInput label="Mã số BHXH" value={f.socialInsuranceNo ?? ''} onChange={(e) => set('socialInsuranceNo', e.currentTarget.value)} />
            <DatePickerInput label="Ngày sinh" valueFormat="DD/MM/YYYY" clearable value={f.birthDate} onChange={(v) => set('birthDate', v)} />
            <TextInput label="Số tài khoản" value={f.bankAccount ?? ''} onChange={(e) => set('bankAccount', e.currentTarget.value)} />
            <TextInput label="Ngân hàng" value={f.bankName ?? ''} onChange={(e) => set('bankName', e.currentTarget.value)} />
            <TextInput label="Điện thoại" value={f.phone ?? ''} onChange={(e) => set('phone', e.currentTarget.value)} />
          </SimpleGrid>
          <Text fw={600} mt="xs">Hợp đồng</Text>
          <SimpleGrid cols={{ base: 1, sm: 3 }}>
            <Select label="Loại hợp đồng" data={CONTRACT_TYPES} value={f.contractType} allowDeselect={false} onChange={(v) => v && onContract(v)} />
            <TextInput label="Số hợp đồng" value={f.contractNo ?? ''} onChange={(e) => set('contractNo', e.currentTarget.value)} />
            <span />
            <DatePickerInput label="Từ ngày" valueFormat="DD/MM/YYYY" value={f.startDate} onChange={(v) => v && set('startDate', v)} />
            <DatePickerInput label="Đến ngày (trống = không thời hạn)" valueFormat="DD/MM/YYYY" clearable value={f.endDate} onChange={(v) => set('endDate', v)} />
          </SimpleGrid>
          <Text fw={600} mt="xs">Lương</Text>
          <SimpleGrid cols={{ base: 1, sm: 3 }}>
            <MoneyInput label="Lương thỏa thuận / thù lao tháng" required value={f.baseSalary} onChange={(v) => set('baseSalary', v)} />
            <MoneyInput label="Lương đóng BHXH" placeholder="Bằng lương thỏa thuận" value={f.insuranceSalary ?? ''} onChange={(v) => set('insuranceSalary', v)} />
            <NumberInput label="Số người phụ thuộc" min={0} max={20} value={f.dependents} onChange={(v) => set('dependents', Number(v) || 0)} />
            <MoneyInput label="Phụ cấp chịu thuế" value={f.taxableAllowance} onChange={(v) => set('taxableAllowance', v)} />
            <MoneyInput label="Phụ cấp không chịu thuế" value={f.nonTaxableAllowance} onChange={(v) => set('nonTaxableAllowance', v)} />
          </SimpleGrid>
          <Text fw={600} mt="xs">Bảo hiểm, thuế, hạch toán</Text>
          <SimpleGrid cols={{ base: 1, sm: 3 }}>
            <Switch mt={28} label="Đóng BHXH, BHYT bắt buộc" checked={f.socialInsurance} onChange={(e) => set('socialInsurance', e.currentTarget.checked)} />
            <Select label="BHTN" value={f.bhtn} allowDeselect={false} onChange={(v) => set('bhtn', v ?? 'auto')}
              data={[{ value: 'auto', label: 'Tự xác định (HĐ từ 3 tháng)' }, { value: 'yes', label: 'Có' }, { value: 'no', label: 'Không' }]} />
            <Select label="Khấu trừ thuế TNCN" data={PIT_METHODS} value={f.pitMethod} allowDeselect={false} onChange={(v) => set('pitMethod', v ?? 'Progressive')} />
            <AccountSelect label="TK chi phí lương" value={f.expenseAccount} onChange={(v) => v && set('expenseAccount', v)} description="6421 quản lý, 622/154 trực tiếp sản xuất" />
            <AccountSelect label="TK phải trả" value={f.payableAccount} onChange={(v) => v && set('payableAccount', v)} description="334 người lao động; CTV có thể dùng 3388" />
            <ProjectSelect label="Dự án mặc định" value={f.projectId} onChange={(v) => set('projectId', v)} />
          </SimpleGrid>
          <Textarea label="Ghi chú" value={f.note ?? ''} autosize minRows={1} onChange={(e) => set('note', e.currentTarget.value)} />
          {editing && <Switch label="Đang làm việc" checked={f.isActive} onChange={(e) => set('isActive', e.currentTarget.checked)} />}
          <Group justify="space-between">
            {editing ? <Button color="red" variant="subtle" onClick={() => remove.mutate(editing.id)} loading={remove.isPending}>Xóa</Button> : <span />}
            <Button onClick={() => save.mutate()} loading={save.isPending}>Lưu</Button>
          </Group>
        </Stack>
      </Modal>
    </>
  );
}
