import { Button, Group, Paper, Select, SimpleGrid, Stack, TextInput } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { useQuery } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { api } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { ScreenHeader } from '../../components/ScreenHeader';
import { useSave } from '../../hooks/useSave';

type Company = { companyName: string; taxCode: string; address: string; director: string | null; chiefAccountant: string | null; accountingRegime: string; vatMethod: string; vatPeriod: string; baseCurrency: string; startDate: string; minWageRegion: number };

export function CompanyPage() {
  const { can } = useAuth();
  const { data } = useQuery({ queryKey: ['company'], queryFn: () => api<Company>('/api/settings/company') });
  const [f, setF] = useState<Company | null>(null);
  useEffect(() => { if (data) setF(data); }, [data]);
  const save = useSave(() => api('/api/settings/company', { method: 'PUT', json: f }), { invalidate: [['company']] });
  if (!f) return null;
  const ro = !can('settings.manage');
  const set = <K extends keyof Company>(k: K, v: Company[K]) => setF({ ...f, [k]: v });

  return (
    <>
      <ScreenHeader title="Thông tin đơn vị" screenId="company" help="thong-tin-don-vi"
        actions={!ro && <Button onClick={() => save.mutate()} loading={save.isPending}>Lưu</Button>} />
      <Paper withBorder p="md" maw={900}>
        <Stack>
          <TextInput label="Tên đơn vị" value={f.companyName} disabled={ro} onChange={(e) => set('companyName', e.currentTarget.value)} />
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <TextInput label="Mã số thuế" value={f.taxCode} disabled={ro} onChange={(e) => set('taxCode', e.currentTarget.value)} />
            <TextInput label="Chế độ kế toán" value={f.accountingRegime} disabled />
          </SimpleGrid>
          <TextInput label="Địa chỉ" value={f.address} disabled={ro} onChange={(e) => set('address', e.currentTarget.value)} />
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <TextInput label="Giám đốc" value={f.director ?? ''} disabled={ro} onChange={(e) => set('director', e.currentTarget.value)} />
            <TextInput label="Kế toán trưởng" value={f.chiefAccountant ?? ''} disabled={ro} onChange={(e) => set('chiefAccountant', e.currentTarget.value)} />
            <Select label="Phương pháp tính thuế GTGT" disabled={ro} value={f.vatMethod} allowDeselect={false} onChange={(v) => set('vatMethod', v ?? 'KhauTru')}
              data={[{ value: 'KhauTru', label: 'Khấu trừ' }, { value: 'TrucTiep', label: 'Trực tiếp' }]} />
            <Select label="Kỳ kê khai thuế GTGT" disabled={ro} value={f.vatPeriod} allowDeselect={false} onChange={(v) => set('vatPeriod', v ?? 'Quy')}
              data={[{ value: 'Quy', label: 'Theo quý' }, { value: 'Thang', label: 'Theo tháng' }]} />
            <DatePickerInput label="Ngày bắt đầu dùng phần mềm" valueFormat="DD/MM/YYYY" disabled={ro} value={f.startDate} onChange={(v) => v && set('startDate', v)} />
            <Select label="Vùng lương tối thiểu" disabled={ro} value={String(f.minWageRegion)} allowDeselect={false} onChange={(v) => set('minWageRegion', Number(v ?? 1))}
              data={['1', '2', '3', '4'].map((x) => ({ value: x, label: `Vùng ${['I', 'II', 'III', 'IV'][Number(x) - 1]}` }))} />
          </SimpleGrid>
          <TextInput label="Đồng tiền hạch toán" value={f.baseCurrency} disabled />
        </Stack>
      </Paper>
      <Group mt="xs" />
    </>
  );
}
