import { Select, Table, Text } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, download } from '../../api/client';
import { ReportToolbar, monthRange } from '../../components/ReportToolbar';
import { ScreenHeader } from '../../components/ScreenHeader';
import { useAccounts } from '../../hooks/catalog';
import { fmtMoney, isoDate } from '../../lib/format';

type Row = { partnerId: string | null; partnerCode: string; partnerName: string; taxCode: string | null; openingDebit: number; openingCredit: number; periodDebit: number; periodCredit: number; closingDebit: number; closingCredit: number };
const NUMS = ['openingDebit', 'openingCredit', 'periodDebit', 'periodCredit', 'closingDebit', 'closingCredit'] as const;

export function PartnerSummaryPage() {
  const nav = useNavigate();
  const { data: accounts = [] } = useAccounts();
  const [range, setRange] = useState(monthRange());
  const [account, setAccount] = useState('131');
  const qs = `account=${account}&from=${isoDate(range.from)}&to=${isoDate(range.to)}`;
  const { data = [] } = useQuery({ queryKey: ['partner-summary', qs], queryFn: () => api<Row[]>(`/api/reports/partner-summary?${qs}`) });
  // TK theo dõi đối tượng ở cấp cao nhất (131, 331, 334, 141, 3388...).
  const options = accounts.filter((a) => a.trackPartner && !accounts.find((p) => p.code === a.parentCode)?.trackPartner)
    .map((a) => ({ value: a.code, label: `${a.code} - ${a.name}` }));
  const total = (k: (typeof NUMS)[number]) => data.reduce((s, r) => s + r[k], 0);

  return (
    <>
      <ScreenHeader title="Tổng hợp công nợ" screenId="partner-summary" help="cong-no" />
      <ReportToolbar range={range} onChange={setRange} onExcel={() => void download(`/api/reports/partner-summary?${qs}&excel=true`, 'TongHopCongNo.xlsx')}>
        <Select label="Tài khoản" w={320} data={options} value={account} onChange={(v) => v && setAccount(v)} allowDeselect={false} searchable />
      </ReportToolbar>
      <Table.ScrollContainer minWidth={1100}>
        <Table striped highlightOnHover withTableBorder withColumnBorders>
          <Table.Thead>
            <Table.Tr><Table.Th rowSpan={2}>Mã</Table.Th><Table.Th rowSpan={2}>Đối tượng</Table.Th><Table.Th rowSpan={2}>MST</Table.Th>
              <Table.Th colSpan={2} ta="center">Số dư đầu kỳ</Table.Th><Table.Th colSpan={2} ta="center">Phát sinh</Table.Th><Table.Th colSpan={2} ta="center">Số dư cuối kỳ</Table.Th></Table.Tr>
            <Table.Tr>{['Nợ', 'Có', 'Nợ', 'Có', 'Nợ', 'Có'].map((x, i) => <Table.Th key={i} ta="right">{x}</Table.Th>)}</Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {data.map((r) => (
              <Table.Tr key={r.partnerId ?? 'none'} style={{ cursor: r.partnerId ? 'pointer' : undefined }}
                onClick={() => r.partnerId && nav(`/so-chi-tiet?tk=${account}&dt=${r.partnerId}&from=${isoDate(range.from)}&to=${isoDate(range.to)}`)}>
                <Table.Td>{r.partnerCode}</Table.Td><Table.Td>{r.partnerName}</Table.Td><Table.Td>{r.taxCode}</Table.Td>
                {NUMS.map((k) => <Table.Td key={k} ta="right">{r[k] ? fmtMoney(r[k]) : ''}</Table.Td>)}
              </Table.Tr>
            ))}
          </Table.Tbody>
          <Table.Tfoot><Table.Tr fw={700}><Table.Td colSpan={3}>Tổng cộng</Table.Td>{NUMS.map((k) => <Table.Td key={k} ta="right">{fmtMoney(total(k))}</Table.Td>)}</Table.Tr></Table.Tfoot>
        </Table>
      </Table.ScrollContainer>
      {data.length === 0 && <Text c="dimmed" ta="center" py="lg">Không có số liệu.</Text>}
      <Text size="xs" c="dimmed" mt="xs">Bấm vào một đối tượng để xem sổ chi tiết công nợ.</Text>
    </>
  );
}
