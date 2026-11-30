import { Alert, Anchor, Badge, Button, Card, Group, NumberInput, Select, SimpleGrid, Table, Tabs, Text, Title } from '@mantine/core';
import { IconFileSpreadsheet } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { api, download } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { ScreenHeader } from '../../components/ScreenHeader';
import { useSave } from '../../hooks/useSave';
import { fmtDate, fmtMoney } from '../../lib/format';

type RateRow = { rate: string; amount: number; tax: number; invoices: number };
type InvRow = { id: string; issueDate: string; series: string; number: string; partnerName: string; taxCode: string | null; rate: string; amount: number; tax: number; voucherNumber: string | null };
type Summary = {
  year: number; quarter: number; from: string; to: string; carriedForward: number; purchaseValue: number; inputTax: number; otherInputTax: number; deductible: number;
  sales: RateRow[]; otherOutputTax: number; salesValue: number; outputTax: number; revenue: number; payable: number; carryNext: number;
  offsetDone: boolean; offsetVoucherId: string | null; purchases: RateRow[]; purchaseInvoices: InvRow[]; saleInvoices: InvRow[];
};

const rateLabel = (r: string) => (r === 'KCT' ? 'Không chịu thuế' : r === 'KKKNT' ? 'Không kê khai, nộp thuế' : r.endsWith('%') ? r : `${r}`);

function Line({ code, label, value, bold }: { code: string; label: string; value: number; bold?: boolean }) {
  return (
    <Table.Tr fw={bold ? 700 : undefined}>
      <Table.Td w={60}>[{code}]</Table.Td><Table.Td>{label}</Table.Td><Table.Td ta="right" w={180}>{fmtMoney(value)}</Table.Td>
    </Table.Tr>
  );
}

function InvoiceTable({ rows, sales }: { rows: InvRow[]; sales?: boolean }) {
  if (rows.length === 0) return <Text c="dimmed" py="md">Không có hóa đơn đã hạch toán trong quý.</Text>;
  return (
    <Table.ScrollContainer minWidth={900}>
      <Table striped fz="sm">
        <Table.Thead><Table.Tr><Table.Th>Ngày HĐ</Table.Th><Table.Th>Ký hiệu</Table.Th><Table.Th>Số</Table.Th><Table.Th>{sales ? 'Người mua' : 'Người bán'}</Table.Th><Table.Th>MST</Table.Th>
          <Table.Th>Thuế suất</Table.Th><Table.Th ta="right">Chưa thuế</Table.Th><Table.Th ta="right">Thuế GTGT</Table.Th><Table.Th>Chứng từ</Table.Th></Table.Tr></Table.Thead>
        <Table.Tbody>{rows.map((r, i) => (
          <Table.Tr key={`${r.id}-${i}`}><Table.Td>{fmtDate(r.issueDate)}</Table.Td><Table.Td>{r.series}</Table.Td><Table.Td>{r.number}</Table.Td><Table.Td>{r.partnerName}</Table.Td>
            <Table.Td>{r.taxCode}</Table.Td><Table.Td>{rateLabel(r.rate)}</Table.Td><Table.Td ta="right">{fmtMoney(r.amount)}</Table.Td><Table.Td ta="right">{fmtMoney(r.tax)}</Table.Td><Table.Td>{r.voucherNumber}</Table.Td></Table.Tr>
        ))}</Table.Tbody>
      </Table>
    </Table.ScrollContainer>
  );
}

export function VatPage() {
  const { can } = useAuth();
  const now = new Date();
  const [year, setYear] = useState(now.getFullYear());
  const [quarter, setQuarter] = useState(String(Math.floor(now.getMonth() / 3) + 1));
  const { data: s } = useQuery({ queryKey: ['vat', year, quarter], queryFn: () => api<Summary>(`/api/vat/${year}/${quarter}`) });
  const offset = useSave(() => api<{ id: string; number: string }>(`/api/vat/${year}/${quarter}/offset`, { method: 'POST' }),
    { invalidate: [['vat'], ['vouchers']], success: 'Đã lập bút toán khấu trừ thuế GTGT' });
  const base = `/api/vat/${year}/${quarter}/invoices.xlsx`;

  return (
    <>
      <ScreenHeader title="Thuế GTGT theo quý" screenId="vat" help="thue-gtgt" />
      <Group mb="md" align="flex-end">
        <Select label="Quý" w={100} value={quarter} onChange={(v) => v && setQuarter(v)} data={['1', '2', '3', '4']} allowDeselect={false} />
        <NumberInput label="Năm" w={110} value={year} onChange={(v) => setYear(Number(v) || year)} />
        <Button variant="light" leftSection={<IconFileSpreadsheet size={16} />} onClick={() => void download(base, `BangKeMuaVao_Q${quarter}_${year}.xlsx`)}>Bảng kê mua vào</Button>
        <Button variant="light" leftSection={<IconFileSpreadsheet size={16} />} onClick={() => void download(`${base}?sales=true`, `BangKeBanRa_Q${quarter}_${year}.xlsx`)}>Bảng kê bán ra</Button>
      </Group>
      {s && (
        <>
          <Alert variant="light" mb="md">
            Số liệu tổng hợp từ sổ để lập tờ khai 01/GTGT trên phần mềm của cơ quan thuế (eTax / HTKK). Phần mềm không nộp tờ khai thay bạn.
            Chỉ tiêu theo mẫu 01/GTGT (TT 80/2021); kiểm tra lại với mẫu hiện hành trước khi nộp.
          </Alert>
          <SimpleGrid cols={{ base: 1, lg: 2 }}>
            <Card withBorder>
              <Title order={5} mb="sm">Chỉ tiêu tờ khai quý {s.quarter}/{s.year} ({fmtDate(s.from)} – {fmtDate(s.to)})</Title>
              <Table>
                <Table.Tbody>
                  <Line code="22" label="Thuế GTGT còn được khấu trừ kỳ trước chuyển sang" value={s.carriedForward} />
                  <Line code="23" label="Giá trị hàng hóa, dịch vụ mua vào" value={s.purchaseValue} />
                  <Line code="24" label="Thuế GTGT của hàng hóa, dịch vụ mua vào" value={s.inputTax + s.otherInputTax} />
                  <Line code="25" label="Thuế GTGT được khấu trừ kỳ này" value={s.deductible} bold />
                  <Line code="34" label="Tổng doanh thu hàng hóa, dịch vụ bán ra" value={s.salesValue} />
                  <Line code="35" label="Tổng thuế GTGT của hàng hóa, dịch vụ bán ra" value={s.outputTax} bold />
                  <Line code="40a" label="Thuế GTGT phải nộp" value={s.payable} bold />
                  <Line code="43" label="Thuế GTGT còn được khấu trừ chuyển kỳ sau" value={s.carryNext} bold />
                </Table.Tbody>
              </Table>
              {(s.otherInputTax !== 0 || s.otherOutputTax !== 0) && (
                <Text size="xs" c="dimmed" mt="xs">
                  Gồm thuế ghi sổ ngoài hóa đơn đã nhập: đầu vào {fmtMoney(s.otherInputTax)}, đầu ra {fmtMoney(s.otherOutputTax)}. Các khoản này cần có hóa đơn tương ứng khi kê khai.
                </Text>
              )}
              <Text size="xs" c="dimmed" mt="xs">Doanh thu TK 511 trong quý (đối chiếu): {fmtMoney(s.revenue)}</Text>
              <Group mt="md">
                {s.offsetDone
                  ? <Badge color="green" variant="light">Đã khấu trừ cuối quý{s.offsetVoucherId && <> · <Anchor component={Link} to={`/chung-tu/${s.offsetVoucherId}`} size="xs">xem chứng từ</Anchor></>}</Badge>
                  : can('accounting.post') && <Button onClick={() => offset.mutate()} loading={offset.isPending} disabled={s.outputTax === 0 && s.deductible === 0}>Lập bút toán khấu trừ (Nợ 33311 / Có 133)</Button>}
              </Group>
            </Card>
            <Card withBorder>
              <Title order={5} mb="sm">Theo thuế suất</Title>
              <Table fz="sm">
                <Table.Thead><Table.Tr><Table.Th /><Table.Th>Thuế suất</Table.Th><Table.Th ta="right">Số HĐ</Table.Th><Table.Th ta="right">Chưa thuế</Table.Th><Table.Th ta="right">Thuế</Table.Th></Table.Tr></Table.Thead>
                <Table.Tbody>
                  {s.purchases.map((r) => <Table.Tr key={`p${r.rate}`}><Table.Td>Mua vào</Table.Td><Table.Td>{rateLabel(r.rate)}</Table.Td><Table.Td ta="right">{r.invoices}</Table.Td><Table.Td ta="right">{fmtMoney(r.amount)}</Table.Td><Table.Td ta="right">{fmtMoney(r.tax)}</Table.Td></Table.Tr>)}
                  {s.sales.map((r) => <Table.Tr key={`s${r.rate}`}><Table.Td>Bán ra</Table.Td><Table.Td>{rateLabel(r.rate)}</Table.Td><Table.Td ta="right">{r.invoices}</Table.Td><Table.Td ta="right">{fmtMoney(r.amount)}</Table.Td><Table.Td ta="right">{fmtMoney(r.tax)}</Table.Td></Table.Tr>)}
                </Table.Tbody>
              </Table>
              {s.purchases.length + s.sales.length === 0 && <Text c="dimmed" size="sm">Chưa có hóa đơn đã hạch toán trong quý.</Text>}
            </Card>
          </SimpleGrid>
          <Tabs defaultValue="in" mt="md">
            <Tabs.List><Tabs.Tab value="in">Hóa đơn mua vào ({s.purchaseInvoices.length})</Tabs.Tab><Tabs.Tab value="out">Hóa đơn bán ra ({s.saleInvoices.length})</Tabs.Tab></Tabs.List>
            <Tabs.Panel value="in" pt="sm"><InvoiceTable rows={s.purchaseInvoices} /></Tabs.Panel>
            <Tabs.Panel value="out" pt="sm"><InvoiceTable rows={s.saleInvoices} sales /></Tabs.Panel>
          </Tabs>
        </>
      )}
    </>
  );
}
