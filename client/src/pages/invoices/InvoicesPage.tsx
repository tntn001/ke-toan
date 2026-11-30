import { Alert, Badge, Button, Drawer, FileButton, Group, List, Modal, Select, Stack, Switch, Table, Text, TextInput } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { IconDownload, IconUpload } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { api, download } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { AccountSelect, PartnerSelect, ProjectSelect } from '../../components/Pickers';
import { ReportToolbar, monthRange } from '../../components/ReportToolbar';
import { ScreenHeader } from '../../components/ScreenHeader';
import { useSave } from '../../hooks/useSave';
import { fmtDate, fmtMoney, fmtNumber, isoDate } from '../../lib/format';

type Row = {
  id: string; templateCode: string | null; series: string; number: string; issueDate: string; sellerTaxCode: string; sellerName: string;
  buyerTaxCode: string | null; buyerName: string | null; currency: string; totalBeforeTax: number; totalTax: number; totalAmount: number;
  status: 'New' | 'Booked' | 'Excluded'; voucherId: string | null; voucherNumber: string | null; note: string | null;
};
type Detail = Row & {
  taxAuthorityCode: string | null; sellerAddress: string | null; buyerName: string | null; paymentMethod: string | null; fileName: string | null;
  lines: { lineNo: number; kind: number; name: string; unit: string | null; quantity: number | null; unitPrice: number | null; amount: number; vatRate: string; vatAmount: number }[];
  byRate: { rate: string; amount: number; tax: number }[];
};
type ImportResult = { fileName: string; ok: boolean; message: string; warnings: string[] };

const STATUS: Record<Row['status'], { label: string; color: string }> = {
  New: { label: 'Chưa hạch toán', color: 'yellow' },
  Booked: { label: 'Đã hạch toán', color: 'green' },
  Excluded: { label: 'Không hạch toán', color: 'gray' },
};

const CFG = {
  Purchase: {
    title: 'Hóa đơn đầu vào', screenId: 'purchase-invoices', help: 'hoa-don-dau-vao', party: 'Người bán', mainAccount: '6427',
    empty: 'Chưa có hóa đơn trong kỳ. Tải file XML từ email nhà cung cấp hoặc từ hoadondientu.gdt.gov.vn rồi bấm "Nhập file XML".',
    bookText: 'Phần mềm lập chứng từ mua hàng: Nợ TK dưới đây, Nợ 1331 / Có 331 (theo người bán).',
    accountLabel: 'TK Nợ (chi phí, tài sản, hàng hóa)', accountHint: 'Ví dụ 6427 dịch vụ mua ngoài, 6423 đồ dùng văn phòng, 242 chi phí chờ phân bổ, 211 TSCĐ hữu hình',
  },
  Sale: {
    title: 'Hóa đơn bán ra', screenId: 'sales-invoices', help: 'hoa-don-ban-ra', party: 'Người mua', mainAccount: '5111',
    empty: 'Chưa có hóa đơn trong kỳ. Sau khi lập và ký hóa đơn trên BKAV eHoadon, tải file XML về rồi bấm "Nhập file XML".',
    bookText: 'Phần mềm lập chứng từ bán hàng: Nợ 131 (theo người mua) / Có TK doanh thu dưới đây, Có 33311.',
    accountLabel: 'TK Có (doanh thu)', accountHint: '5111 dịch vụ (hình ảnh, gia công phần mềm), 5112 bán hàng trong ứng dụng, 5113 quảng cáo, 5118 khác',
  },
} as const;

export const PurchaseInvoicesPage = () => <InvoicesPage direction="Purchase" key="Purchase" />;
export const SalesInvoicesPage = () => <InvoicesPage direction="Sale" key="Sale" />;

function InvoicesPage({ direction }: { direction: 'Purchase' | 'Sale' }) {
  const cfg = CFG[direction];
  const sale = direction === 'Sale';
  const party = (r: Row) => (sale ? { name: r.buyerName ?? '', tax: r.buyerTaxCode ?? '' } : { name: r.sellerName, tax: r.sellerTaxCode });
  const { can } = useAuth();
  const [range, setRange] = useState(monthRange());
  const [status, setStatus] = useState<string | null>(null);
  const [q, setQ] = useState('');
  const [results, setResults] = useState<ImportResult[] | null>(null);
  const [openId, setOpenId] = useState<string | null>(null);
  const [booking, setBooking] = useState<Row | null>(null);
  const [book, setBook] = useState({ mainAccount: cfg.mainAccount as string | null, postingDate: null as string | null, projectId: null as string | null, partnerId: null as string | null, description: '', post: true });

  const params = new URLSearchParams({ direction, from: isoDate(range.from)!, to: isoDate(range.to)! });
  if (status) params.set('status', status);
  if (q.trim()) params.set('q', q.trim());
  const { data = [] } = useQuery({ queryKey: ['invoices', params.toString()], queryFn: () => api<Row[]>(`/api/invoices?${params}`) });
  const { data: detail } = useQuery({ queryKey: ['invoice', openId], queryFn: () => api<Detail>(`/api/invoices/${openId}`), enabled: !!openId });
  const inv = [['invoices'], ['invoice'], ['vouchers'], ['partners']];

  const upload = useSave(async (files: File[]) => {
    const fd = new FormData();
    files.forEach((f) => fd.append('files', f));
    return api<ImportResult[]>(`/api/invoices/import?direction=${direction}`, { method: 'POST', body: fd });
  }, { invalidate: inv, success: false, onSuccess: setResults });
  const doBook = useSave(() => api<{ id: string; number: string }>(`/api/invoices/${booking!.id}/book`, {
    method: 'POST', json: { ...book, description: book.description || null },
  }), { invalidate: inv, success: 'Đã lập chứng từ', onSuccess: () => setBooking(null) });
  const setExcluded = useSave(({ id, excluded }: { id: string; excluded: boolean }) => api(`/api/invoices/${id}/status?excluded=${excluded}`, { method: 'POST' }), { invalidate: inv });
  const remove = useSave((id: string) => api(`/api/invoices/${id}`, { method: 'DELETE' }), { invalidate: inv, success: 'Đã xóa', onSuccess: () => setOpenId(null) });

  const totals = data.reduce((s, r) => ({ a: s.a + r.totalBeforeTax, t: s.t + r.totalTax, g: s.g + r.totalAmount }), { a: 0, t: 0, g: 0 });
  const editable = can('accounting.edit');

  return (
    <>
      <ScreenHeader title={cfg.title} screenId={cfg.screenId} help={cfg.help}
        actions={editable && (
          <FileButton multiple accept=".xml,application/xml,text/xml" onChange={(f) => f.length && upload.mutate(f)}>
            {(props) => <Button leftSection={<IconUpload size={16} />} loading={upload.isPending} {...props}>Nhập file XML</Button>}
          </FileButton>
        )} />
      <ReportToolbar range={range} onChange={setRange}>
        <Select label="Trạng thái" placeholder="Tất cả" clearable w={170} value={status} onChange={setStatus}
          data={Object.entries(STATUS).map(([value, s]) => ({ value, label: s.label }))} />
        <TextInput label="Tìm" placeholder={`Số HĐ, ${cfg.party.toLowerCase()}, MST`} value={q} onChange={(e) => setQ(e.currentTarget.value)} w={220} />
      </ReportToolbar>
      <Table.ScrollContainer minWidth={1000}>
        <Table striped highlightOnHover>
          <Table.Thead>
            <Table.Tr><Table.Th>Ngày HĐ</Table.Th><Table.Th>Ký hiệu</Table.Th><Table.Th>Số</Table.Th><Table.Th>{cfg.party}</Table.Th><Table.Th>MST</Table.Th>
              <Table.Th ta="right">Tiền hàng</Table.Th><Table.Th ta="right">Thuế GTGT</Table.Th><Table.Th ta="right">Tổng</Table.Th><Table.Th>Trạng thái</Table.Th><Table.Th /></Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {data.map((r) => (
              <Table.Tr key={r.id}>
                <Table.Td>{fmtDate(r.issueDate)}</Table.Td><Table.Td>{r.templateCode}{r.series}</Table.Td>
                <Table.Td><Text component="button" c="teal" style={{ background: 'none', border: 0, cursor: 'pointer', padding: 0 }} onClick={() => setOpenId(r.id)}>{r.number}</Text></Table.Td>
                <Table.Td>{party(r).name}{r.note && <Text size="xs" c="orange">{r.note}</Text>}</Table.Td><Table.Td>{party(r).tax}</Table.Td>
                <Table.Td ta="right">{fmtMoney(r.totalBeforeTax)}</Table.Td><Table.Td ta="right">{fmtMoney(r.totalTax)}</Table.Td><Table.Td ta="right">{fmtMoney(r.totalAmount)}</Table.Td>
                <Table.Td>
                  <Badge variant="light" color={STATUS[r.status].color}>{STATUS[r.status].label}</Badge>
                  {r.voucherId && <Text size="xs"><Link to={`/chung-tu/${r.voucherId}`}>{r.voucherNumber}</Link></Text>}
                </Table.Td>
                <Table.Td>
                  {editable && r.status === 'New' && (
                    <Button size="compact-xs" onClick={() => { setBooking(r); setBook({ ...book, postingDate: r.issueDate, description: '', partnerId: null }); }}>Hạch toán</Button>
                  )}
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
          <Table.Tfoot>
            <Table.Tr fw={700}><Table.Td colSpan={5}>Cộng {data.length} hóa đơn</Table.Td><Table.Td ta="right">{fmtMoney(totals.a)}</Table.Td><Table.Td ta="right">{fmtMoney(totals.t)}</Table.Td><Table.Td ta="right">{fmtMoney(totals.g)}</Table.Td><Table.Td colSpan={2} /></Table.Tr>
          </Table.Tfoot>
        </Table>
      </Table.ScrollContainer>
      {data.length === 0 && <Text c="dimmed" ta="center" py="lg">{cfg.empty}</Text>}

      <Modal opened={!!results} onClose={() => setResults(null)} title="Kết quả nhập hóa đơn" size="lg">
        <Stack gap="xs">
          {results?.map((r, i) => (
            <Alert key={i} color={r.ok ? (r.warnings.length ? 'orange' : 'green') : 'red'} variant="light" title={r.fileName}>
              {r.message}
              {r.warnings.length > 0 && <List size="sm">{r.warnings.map((w, j) => <List.Item key={j}>{w}</List.Item>)}</List>}
            </Alert>
          ))}
        </Stack>
      </Modal>

      <Modal opened={!!booking} onClose={() => setBooking(null)} title={`Hạch toán hóa đơn ${booking?.series ?? ''}-${booking?.number ?? ''}`}>
        <Stack>
          <Text size="sm">{booking && party(booking).name}: tiền hàng {fmtMoney(booking?.totalBeforeTax)}, thuế {fmtMoney(booking?.totalTax)}. {cfg.bookText}</Text>
          <AccountSelect label={cfg.accountLabel} value={book.mainAccount} onChange={(v) => setBook({ ...book, mainAccount: v })} required
            description={cfg.accountHint} />
          <PartnerSelect label={sale ? 'Khách hàng' : 'Nhà cung cấp'} value={book.partnerId} onChange={(v) => setBook({ ...book, partnerId: v })}
            description={`Để trống: tự tìm hoặc tạo theo MST ${cfg.party.toLowerCase()} trên hóa đơn`} />
          <DatePickerInput label="Ngày hạch toán" valueFormat="DD/MM/YYYY" value={book.postingDate} onChange={(v) => setBook({ ...book, postingDate: v })} />
          <ProjectSelect label="Dự án" value={book.projectId} onChange={(v) => setBook({ ...book, projectId: v })} />
          <TextInput label="Diễn giải" placeholder="Tự sinh nếu để trống" value={book.description} onChange={(e) => setBook({ ...book, description: e.currentTarget.value })} />
          {can('accounting.post') && <Switch label="Ghi sổ luôn" checked={book.post} onChange={(e) => setBook({ ...book, post: e.currentTarget.checked })} />}
          <Group justify="flex-end"><Button onClick={() => doBook.mutate()} loading={doBook.isPending} disabled={!book.mainAccount}>Lập chứng từ</Button></Group>
        </Stack>
      </Modal>

      <Drawer opened={!!openId} onClose={() => setOpenId(null)} position="right" size="xl" title={detail ? `Hóa đơn ${detail.templateCode ?? ''}${detail.series} số ${detail.number}` : ''}>
        {detail && (
          <Stack>
            <Text size="sm"><b>Người bán:</b> {detail.sellerName} – MST {detail.sellerTaxCode}<br />{detail.sellerAddress}</Text>
            <Text size="sm"><b>Người mua:</b> {detail.buyerName} – MST {detail.buyerTaxCode}</Text>
            <Text size="sm"><b>Ngày:</b> {fmtDate(detail.issueDate)} · <b>Mã CQT:</b> {detail.taxAuthorityCode ?? 'không có'} · <b>Thanh toán:</b> {detail.paymentMethod} · <b>Tiền tệ:</b> {detail.currency}</Text>
            <Table withTableBorder fz="sm">
              <Table.Thead><Table.Tr><Table.Th>#</Table.Th><Table.Th>Tên hàng hóa, dịch vụ</Table.Th><Table.Th ta="right">SL</Table.Th><Table.Th ta="right">Đơn giá</Table.Th><Table.Th ta="right">Thành tiền</Table.Th><Table.Th>TS</Table.Th><Table.Th ta="right">Thuế</Table.Th></Table.Tr></Table.Thead>
              <Table.Tbody>
                {detail.lines.map((l) => (
                  <Table.Tr key={l.lineNo}><Table.Td>{l.lineNo}</Table.Td><Table.Td>{l.name}{l.kind === 3 && <Badge ml={4} size="xs">Chiết khấu</Badge>}</Table.Td>
                    <Table.Td ta="right">{fmtNumber(l.quantity)}</Table.Td><Table.Td ta="right">{fmtMoney(l.unitPrice)}</Table.Td><Table.Td ta="right">{fmtMoney(l.amount)}</Table.Td>
                    <Table.Td>{l.vatRate}</Table.Td><Table.Td ta="right">{fmtMoney(l.vatAmount)}</Table.Td></Table.Tr>
                ))}
              </Table.Tbody>
              <Table.Tfoot>
                {detail.byRate.map((r) => <Table.Tr key={r.rate}><Table.Td colSpan={4}>Cộng thuế suất {r.rate}</Table.Td><Table.Td ta="right">{fmtMoney(r.amount)}</Table.Td><Table.Td /><Table.Td ta="right">{fmtMoney(r.tax)}</Table.Td></Table.Tr>)}
                <Table.Tr fw={700}><Table.Td colSpan={4}>Tổng thanh toán</Table.Td><Table.Td colSpan={3} ta="right">{fmtMoney(detail.totalAmount)}</Table.Td></Table.Tr>
              </Table.Tfoot>
            </Table>
            {detail.note && <Alert color="orange" variant="light">{detail.note}</Alert>}
            <Group>
              <Button variant="default" leftSection={<IconDownload size={16} />} onClick={() => void download(`/api/invoices/${detail.id}/xml`, `${detail.series}_${detail.number}.xml`)}>Tải file XML</Button>
              {editable && detail.status === 'New' && <Button variant="light" color="gray" onClick={() => setExcluded.mutate({ id: detail.id, excluded: true })}>Không hạch toán</Button>}
              {editable && detail.status === 'Excluded' && <Button variant="light" onClick={() => setExcluded.mutate({ id: detail.id, excluded: false })}>Đưa lại vào danh sách hạch toán</Button>}
              {editable && detail.status !== 'Booked' && <Button variant="subtle" color="red" onClick={() => remove.mutate(detail.id)}>Xóa</Button>}
            </Group>
          </Stack>
        )}
      </Drawer>
    </>
  );
}
