import { Checkbox, Select, Table, Text } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, download } from '../../api/client';
import { ReportToolbar, monthRange } from '../../components/ReportToolbar';
import { ScreenHeader } from '../../components/ScreenHeader';
import { fmtMoney, isoDate } from '../../lib/format';

type Row = { code: string; name: string; level: number; isLeaf: boolean; openingDebit: number; openingCredit: number; periodDebit: number; periodCredit: number; closingDebit: number; closingCredit: number };
const NUMS = ['openingDebit', 'openingCredit', 'periodDebit', 'periodCredit', 'closingDebit', 'closingCredit'] as const;

export function TrialBalancePage() {
  const nav = useNavigate();
  const [range, setRange] = useState(monthRange());
  const [level, setLevel] = useState<string>('all');
  const [hideZero, setHideZero] = useState(true);
  const qs = `from=${isoDate(range.from)}&to=${isoDate(range.to)}`;
  const { data = [], isFetching } = useQuery({ queryKey: ['trial-balance', qs], queryFn: () => api<Row[]>(`/api/reports/trial-balance?${qs}`) });

  const rows = data.filter((r) => (level === 'all' || r.level <= Number(level)) && (!hideZero || NUMS.some((k) => r[k] !== 0)));
  const totals = Object.fromEntries(NUMS.map((k) => [k, data.filter((r) => r.level === 1).reduce((s, r) => s + r[k], 0)])) as Record<(typeof NUMS)[number], number>;

  return (
    <>
      <ScreenHeader title="Bảng cân đối tài khoản" screenId="trial-balance" help="bao-cao-so-sach" />
      <ReportToolbar range={range} onChange={setRange} onExcel={() => void download(`/api/reports/trial-balance?${qs}&excel=true`, 'BangCanDoiTaiKhoan.xlsx')}>
        <Select label="Cấp TK" w={120} value={level} onChange={(v) => setLevel(v ?? 'all')} allowDeselect={false}
          data={[{ value: '1', label: 'Cấp 1' }, { value: '2', label: 'Đến cấp 2' }, { value: 'all', label: 'Tất cả' }]} />
        <Checkbox label="Ẩn TK không có số liệu" checked={hideZero} onChange={(e) => setHideZero(e.currentTarget.checked)} mb={8} />
      </ReportToolbar>
      <Table.ScrollContainer minWidth={1000}>
        <Table striped highlightOnHover withTableBorder withColumnBorders>
          <Table.Thead>
            <Table.Tr><Table.Th rowSpan={2}>Số hiệu</Table.Th><Table.Th rowSpan={2}>Tên tài khoản</Table.Th>
              <Table.Th colSpan={2} ta="center">Số dư đầu kỳ</Table.Th><Table.Th colSpan={2} ta="center">Phát sinh trong kỳ</Table.Th><Table.Th colSpan={2} ta="center">Số dư cuối kỳ</Table.Th></Table.Tr>
            <Table.Tr>{['Nợ', 'Có', 'Nợ', 'Có', 'Nợ', 'Có'].map((x, i) => <Table.Th key={i} ta="right">{x}</Table.Th>)}</Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {rows.map((r) => (
              <Table.Tr key={r.code} fw={r.level === 1 ? 700 : 400} style={r.isLeaf ? { cursor: 'pointer' } : undefined}
                onClick={() => r.isLeaf && nav(`/so-chi-tiet?tk=${r.code}&from=${isoDate(range.from)}&to=${isoDate(range.to)}`)}>
                <Table.Td>{r.code}</Table.Td><Table.Td>{r.name}</Table.Td>
                {NUMS.map((k) => <Table.Td key={k} ta="right">{r[k] ? fmtMoney(r[k]) : ''}</Table.Td>)}
              </Table.Tr>
            ))}
          </Table.Tbody>
          <Table.Tfoot>
            <Table.Tr fw={700}><Table.Td colSpan={2}>Tổng cộng</Table.Td>{NUMS.map((k) => <Table.Td key={k} ta="right">{fmtMoney(totals[k])}</Table.Td>)}</Table.Tr>
          </Table.Tfoot>
        </Table>
      </Table.ScrollContainer>
      {!isFetching && (totals.openingDebit !== totals.openingCredit || totals.periodDebit !== totals.periodCredit) &&
        <Text c="red" mt="sm">Cảnh báo: tổng Nợ và tổng Có không bằng nhau. Kiểm tra số dư đầu kỳ.</Text>}
      <Text size="xs" c="dimmed" mt="xs">Bấm vào tài khoản chi tiết để xem sổ chi tiết.</Text>
    </>
  );
}
