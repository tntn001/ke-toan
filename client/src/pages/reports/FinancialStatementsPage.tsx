import { Alert, Button, Group, SegmentedControl, Table } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { IconFileSpreadsheet } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { useState } from 'react';
import { api, download } from '../../api/client';
import { ScreenHeader } from '../../components/ScreenHeader';
import { fmtMoney, isoDate } from '../../lib/format';

type Row = { code: string; name: string; current: number; previous: number; level: number; bold: boolean; note: string | null };

export function FinancialStatementsPage() {
  const [tab, setTab] = useState<'b02' | 'b01'>('b02');
  const [from, setFrom] = useState(dayjs().startOf('year').toDate());
  const [to, setTo] = useState(dayjs().endOf('month').toDate());
  const url = tab === 'b02' ? `/api/reports/income-statement?from=${isoDate(from)}&to=${isoDate(to)}` : `/api/reports/balance-sheet?at=${isoDate(to)}`;
  const { data = [] } = useQuery({ queryKey: ['fs', url], queryFn: () => api<Row[]>(url) });
  const cols = tab === 'b02' ? ['Kỳ này', 'Cùng kỳ năm trước'] : ['Số cuối kỳ', `Số đầu năm (31/12/${to.getFullYear() - 1})`];

  return (
    <>
      <ScreenHeader title="Báo cáo tài chính" screenId="financial-statements" help="bao-cao-tai-chinh" />
      <Group mb="md" align="flex-end">
        <SegmentedControl value={tab} onChange={(v) => setTab(v as typeof tab)} data={[{ value: 'b02', label: 'Kết quả kinh doanh (B02)' }, { value: 'b01', label: 'Tình hình tài chính (B01)' }]} />
        {tab === 'b02' && <DatePickerInput label="Từ ngày" valueFormat="DD/MM/YYYY" value={from} onChange={(v) => v && setFrom(dayjs(v).toDate())} w={150} />}
        <DatePickerInput label={tab === 'b02' ? 'Đến ngày' : 'Tại ngày'} valueFormat="DD/MM/YYYY" value={to} onChange={(v) => v && setTo(dayjs(v).toDate())} w={150} />
        <Button variant="light" leftSection={<IconFileSpreadsheet size={16} />} onClick={() => void download(`${url}&excel=true`, tab === 'b02' ? 'KetQuaKinhDoanh.xlsx' : 'TinhHinhTaiChinh.xlsx')}>Xuất Excel</Button>
      </Group>
      <Alert variant="light" color="yellow" mb="md">
        Số liệu lập tự động từ sổ, bố cục rút gọn theo mã số chỉ tiêu. Trước khi nộp báo cáo năm, đối chiếu với mẫu B01, B02 của Thông tư 99/2025/TT-BTC và kết chuyển lãi lỗ cuối năm.
      </Alert>
      <Table.ScrollContainer minWidth={700}>
        <Table striped withTableBorder withColumnBorders>
          <Table.Thead><Table.Tr><Table.Th>Chỉ tiêu</Table.Th><Table.Th w={80}>Mã số</Table.Th><Table.Th ta="right" w={180}>{cols[0]}</Table.Th><Table.Th ta="right" w={180}>{cols[1]}</Table.Th></Table.Tr></Table.Thead>
          <Table.Tbody>
            {data.map((r) => (
              <Table.Tr key={r.code} fw={r.bold ? 700 : undefined}>
                <Table.Td pl={r.level > 1 ? 32 : undefined} title={r.note ?? undefined}>{r.name}</Table.Td><Table.Td>{r.code}</Table.Td>
                <Table.Td ta="right" c={r.current < 0 ? 'red' : undefined}>{fmtMoney(r.current)}</Table.Td>
                <Table.Td ta="right" c={r.previous < 0 ? 'red' : undefined}>{fmtMoney(r.previous)}</Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      </Table.ScrollContainer>
    </>
  );
}
