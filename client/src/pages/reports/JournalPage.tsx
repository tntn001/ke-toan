import { Table, Text } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { api, download } from '../../api/client';
import { ReportToolbar, monthRange } from '../../components/ReportToolbar';
import { ScreenHeader } from '../../components/ScreenHeader';
import { fmtDate, fmtMoney, isoDate } from '../../lib/format';

type Row = { postingDate: string; number: string; documentDate: string; description: string; debitAccount: string; creditAccount: string; amount: number; voucherId: string };

export function JournalPage() {
  const [range, setRange] = useState(monthRange());
  const qs = `from=${isoDate(range.from)}&to=${isoDate(range.to)}`;
  const { data = [] } = useQuery({ queryKey: ['journal', qs], queryFn: () => api<Row[]>(`/api/reports/journal?${qs}`) });
  const total = data.reduce((s, r) => s + r.amount, 0);
  return (
    <>
      <ScreenHeader title="Sổ Nhật ký chung" screenId="journal" help="bao-cao-so-sach" />
      <ReportToolbar range={range} onChange={setRange} onExcel={() => void download(`/api/reports/journal?${qs}&excel=true`, 'NhatKyChung.xlsx')} />
      <Table.ScrollContainer minWidth={900}>
        <Table striped highlightOnHover withTableBorder>
          <Table.Thead>
            <Table.Tr><Table.Th>Ngày HT</Table.Th><Table.Th>Số CT</Table.Th><Table.Th>Ngày CT</Table.Th><Table.Th>Diễn giải</Table.Th><Table.Th>TK Nợ</Table.Th><Table.Th>TK Có</Table.Th><Table.Th ta="right">Số tiền</Table.Th></Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {data.map((r, i) => (
              <Table.Tr key={i}>
                <Table.Td>{fmtDate(r.postingDate)}</Table.Td><Table.Td><Link to={`/chung-tu/${r.voucherId}`}>{r.number}</Link></Table.Td>
                <Table.Td>{fmtDate(r.documentDate)}</Table.Td><Table.Td>{r.description}</Table.Td>
                <Table.Td>{r.debitAccount}</Table.Td><Table.Td>{r.creditAccount}</Table.Td><Table.Td ta="right">{fmtMoney(r.amount)}</Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
          <Table.Tfoot><Table.Tr fw={700}><Table.Td colSpan={6}>Tổng cộng</Table.Td><Table.Td ta="right">{fmtMoney(total)}</Table.Td></Table.Tr></Table.Tfoot>
        </Table>
      </Table.ScrollContainer>
      {data.length === 0 && <Text c="dimmed" ta="center" py="lg">Không có chứng từ đã ghi sổ trong kỳ.</Text>}
    </>
  );
}
