import { Badge, Button, Group, Menu, Pagination, Select, Table, Text, TextInput } from '@mantine/core';
import { IconPlus, IconTableImport } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { api } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { ReportToolbar, monthRange } from '../../components/ReportToolbar';
import { ScreenHeader } from '../../components/ScreenHeader';
import { fmtDate, fmtMoney, isoDate } from '../../lib/format';
import { VOUCHER_TYPES, type VoucherRow } from './types';
import { VoucherImportModal } from './VoucherImportModal';

const PAGE = 50;

export function VoucherListPage() {
  const [importing, setImporting] = useState(false);
  const { can } = useAuth();
  const nav = useNavigate();
  const [range, setRange] = useState(monthRange());
  const [type, setType] = useState<string | null>(null);
  const [status, setStatus] = useState<string | null>(null);
  const [q, setQ] = useState('');
  const [page, setPage] = useState(1);

  const params = new URLSearchParams({ from: isoDate(range.from)!, to: isoDate(range.to)!, page: String(page), pageSize: String(PAGE) });
  if (type) params.set('type', type);
  if (status) params.set('status', status);
  if (q.trim()) params.set('q', q.trim());
  const { data } = useQuery({ queryKey: ['vouchers', params.toString()], queryFn: () => api<{ total: number; items: VoucherRow[] }>(`/api/vouchers?${params}`) });

  return (
    <>
      <ScreenHeader title="Chứng từ kế toán" screenId="vouchers" help="chung-tu"
        actions={can('accounting.edit') && (<>
          <Button variant="light" leftSection={<IconTableImport size={16} />} onClick={() => setImporting(true)}>Nhập hàng loạt</Button>
          <Menu position="bottom-end">
            <Menu.Target><Button leftSection={<IconPlus size={16} />}>Thêm chứng từ</Button></Menu.Target>
            <Menu.Dropdown>
              {VOUCHER_TYPES.map((t) => <Menu.Item key={t.value} onClick={() => nav(`/chung-tu/moi?loai=${t.value}`)}>{t.label}</Menu.Item>)}
            </Menu.Dropdown>
          </Menu>
        </>)} />
      <VoucherImportModal opened={importing} onClose={() => setImporting(false)} />
      <ReportToolbar range={range} onChange={(r) => { setRange(r); setPage(1); }}>
        <Select label="Loại" placeholder="Tất cả" clearable w={200} value={type} onChange={(v) => { setType(v); setPage(1); }}
          data={[...VOUCHER_TYPES, { value: 'Payroll', label: 'Hạch toán lương' }, { value: 'Depreciation', label: 'Khấu hao, phân bổ' }, { value: 'Closing', label: 'Kết chuyển cuối kỳ' }]} />
        <Select label="Trạng thái" placeholder="Tất cả" clearable w={140} value={status} onChange={(v) => { setStatus(v); setPage(1); }}
          data={[{ value: 'Draft', label: 'Chưa ghi sổ' }, { value: 'Posted', label: 'Đã ghi sổ' }]} />
        <TextInput label="Tìm" placeholder="Số CT, diễn giải, đối tượng" value={q} onChange={(e) => { setQ(e.currentTarget.value); setPage(1); }} w={240} />
      </ReportToolbar>
      <Table.ScrollContainer minWidth={850}>
        <Table striped highlightOnHover>
          <Table.Thead>
            <Table.Tr><Table.Th>Ngày HT</Table.Th><Table.Th>Số CT</Table.Th><Table.Th>Loại</Table.Th><Table.Th>Diễn giải</Table.Th><Table.Th>Đối tượng</Table.Th><Table.Th ta="right">Số tiền</Table.Th><Table.Th>Trạng thái</Table.Th></Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {data?.items.map((v) => (
              <Table.Tr key={v.id} style={{ cursor: 'pointer' }} onClick={() => nav(`/chung-tu/${v.id}`)}>
                <Table.Td>{fmtDate(v.postingDate)}</Table.Td>
                <Table.Td><Link to={`/chung-tu/${v.id}`} onClick={(e) => e.stopPropagation()}>{v.number}</Link></Table.Td>
                <Table.Td>{v.typeName}</Table.Td>
                <Table.Td>{v.description}</Table.Td>
                <Table.Td>{v.partnerName}</Table.Td>
                <Table.Td ta="right">{fmtMoney(v.total)}</Table.Td>
                <Table.Td>{v.status === 'Posted' ? <Badge color="green" variant="light">Đã ghi sổ</Badge> : <Badge color="yellow" variant="light">Chưa ghi sổ</Badge>}</Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      </Table.ScrollContainer>
      {data && data.items.length === 0 && <Text c="dimmed" ta="center" py="lg">Không có chứng từ trong khoảng thời gian này.</Text>}
      {data && data.total > PAGE && <Group justify="center" mt="md"><Pagination total={Math.ceil(data.total / PAGE)} value={page} onChange={setPage} /></Group>}
    </>
  );
}
