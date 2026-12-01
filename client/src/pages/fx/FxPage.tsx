import { ActionIcon, Alert, Anchor, Button, Card, Group, NumberInput, SegmentedControl, Select, SimpleGrid, Stack, Switch, Table, Tabs, Text, TextInput, Title } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { IconTrash } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { api } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { AccountSelect, PartnerSelect } from '../../components/Pickers';
import { ScreenHeader } from '../../components/ScreenHeader';
import { useSave } from '../../hooks/useSave';
import { fmtDate, fmtMoney, isoDate } from '../../lib/format';

type Rate = { id: string; date: string; currency: string; buyRate: number; sellRate: number; source: string | null };
type Position = { account: string; accountName: string; partnerId: string | null; partnerCode: string | null; partnerName: string | null; currency: string; fc: number; vnd: number; bookRate: number | null };
type Line = { debit: string; credit: string; amount: number; amountFc: number; note: string };
type Reval = { date: string; currency: string; buyRate: number; sellRate: number; rows: { account: string; partnerName: string | null; fc: number; vnd: number; rate: number; revalued: number; diff: number }[]; gain: number; loss: number; done: boolean };

const fmtFc = (v: number | null | undefined) => (v == null ? '' : v.toLocaleString('vi-VN', { minimumFractionDigits: 2, maximumFractionDigits: 2 }));
const today = () => isoDate(new Date())!;

/** Mẫu nghiệp vụ ngoại tệ thường gặp của công ty. rate: tỷ giá mặc định lấy từ bảng tỷ giá. */
const PRESETS = [
  { key: 'revenue', label: 'Ghi nhận doanh thu store / quảng cáo', type: 'Sale', debit: '131', credit: '5112', rate: 'buy' as const, partnerSide: 'debit' as const,
    hint: 'Nợ 131 (Google, Apple, mạng quảng cáo) / Có 5112 (IAP) hoặc 5113 (quảng cáo), theo tỷ giá mua của ngân hàng tại ngày ghi nhận.' },
  { key: 'receive', label: 'Nhận tiền ngoại tệ về tài khoản', type: 'BankReceipt', debit: '1122', credit: '131', rate: 'buy' as const, partnerSide: 'credit' as const,
    hint: 'Nợ 1122 theo tỷ giá ngày nhận / Có 131 theo tỷ giá ghi sổ; chênh lệch tự vào 515 hoặc 635.' },
  { key: 'receiveVnd', label: 'Nhận tiền ngoại tệ, ngân hàng quy đổi thẳng vào TK VND', type: 'BankReceipt', debit: '1121', credit: '131', rate: 'buy' as const, partnerSide: 'credit' as const,
    hint: 'Dùng khi tiền USD về tài khoản VND và ngân hàng tự quy đổi. Nhập tỷ giá ngân hàng áp dụng (số VND thực nhận chia số USD). Nợ 1121 số VND thực nhận / Có 131 theo tỷ giá ghi sổ; chênh lệch vào 515/635.' },
  { key: 'sell', label: 'Bán ngoại tệ lấy VND', type: 'BankReceipt', debit: '1121', credit: '1122', rate: 'buy' as const, partnerSide: null,
    hint: 'Nhập tỷ giá ngân hàng mua thực tế. Nợ 1121 số VND thực nhận / Có 1122 theo tỷ giá ghi sổ; chênh lệch vào 515/635.' },
  { key: 'expense', label: 'Chi phí trả bằng ngoại tệ', type: 'BankPayment', debit: '6427', credit: '1122', rate: 'sell' as const, partnerSide: null,
    hint: 'Chi phí ghi theo tỷ giá ghi sổ của 1122, không phát sinh chênh lệch.' },
  { key: 'pay', label: 'Trả nhà cung cấp nước ngoài', type: 'BankPayment', debit: '331', credit: '1122', rate: 'sell' as const, partnerSide: 'debit' as const,
    hint: 'Nợ 331 theo tỷ giá ghi sổ khoản nợ / Có 1122 theo tỷ giá ghi sổ tiền; chênh lệch vào 515/635.' },
];

function RatesTab() {
  const { can } = useAuth();
  const { data = [] } = useQuery({ queryKey: ['fx-rates'], queryFn: () => api<Rate[]>('/api/fx/rates') });
  const [form, setForm] = useState({ date: today(), currency: 'USD', buyRate: 0 as number, sellRate: 0 as number, source: 'MBBank' });
  const save = useSave(() => api('/api/fx/rates', { method: 'PUT', json: form }), { invalidate: [['fx-rates'], ['fx-reval']], success: 'Đã lưu tỷ giá' });
  const del = useSave((id: string) => api(`/api/fx/rates/${id}`, { method: 'DELETE' }), { invalidate: [['fx-rates']], success: 'Đã xóa' });
  return (
    <Stack>
      {can('accounting.edit') && (
        <Group align="flex-end">
          <DatePickerInput label="Ngày" valueFormat="DD/MM/YYYY" w={140} value={form.date} onChange={(v) => v && setForm({ ...form, date: v })} />
          <TextInput label="Loại tiền" w={90} value={form.currency} onChange={(e) => setForm({ ...form, currency: e.currentTarget.value.toUpperCase() })} />
          <NumberInput label="Tỷ giá mua" w={140} thousandSeparator="." decimalSeparator="," min={0} value={form.buyRate} onChange={(v) => setForm({ ...form, buyRate: Number(v) || 0 })} />
          <NumberInput label="Tỷ giá bán" w={140} thousandSeparator="." decimalSeparator="," min={0} value={form.sellRate} onChange={(v) => setForm({ ...form, sellRate: Number(v) || 0 })} />
          <TextInput label="Nguồn" w={160} value={form.source} onChange={(e) => setForm({ ...form, source: e.currentTarget.value })} />
          <Button onClick={() => save.mutate()} loading={save.isPending} disabled={!form.buyRate || !form.sellRate}>Lưu tỷ giá</Button>
        </Group>
      )}
      <Text size="xs" c="dimmed">Tỷ giá mua chuyển khoản và tỷ giá bán của ngân hàng công ty giao dịch (MBBank), tại ngày phát sinh nghiệp vụ và ngày đánh giá lại. Nhập lại cùng ngày thì ghi đè.</Text>
      <Table striped maw={760}>
        <Table.Thead><Table.Tr><Table.Th>Ngày</Table.Th><Table.Th>Loại tiền</Table.Th><Table.Th ta="right">Mua</Table.Th><Table.Th ta="right">Bán</Table.Th><Table.Th>Nguồn</Table.Th><Table.Th /></Table.Tr></Table.Thead>
        <Table.Tbody>{data.map((r) => (
          <Table.Tr key={r.id}><Table.Td>{fmtDate(r.date)}</Table.Td><Table.Td>{r.currency}</Table.Td><Table.Td ta="right">{fmtMoney(r.buyRate)}</Table.Td><Table.Td ta="right">{fmtMoney(r.sellRate)}</Table.Td><Table.Td>{r.source}</Table.Td>
            <Table.Td>{can('accounting.edit') && <ActionIcon variant="subtle" color="red" aria-label="Xóa" onClick={() => del.mutate(r.id)}><IconTrash size={16} /></ActionIcon>}</Table.Td></Table.Tr>
        ))}</Table.Tbody>
      </Table>
    </Stack>
  );
}

function PositionsTab() {
  const [at, setAt] = useState(today());
  const { data = [] } = useQuery({ queryKey: ['fx-positions', at], queryFn: () => api<Position[]>(`/api/fx/positions?at=${at}`) });
  return (
    <Stack>
      <DatePickerInput label="Tại ngày" valueFormat="DD/MM/YYYY" w={160} value={at} onChange={(v) => v && setAt(v)} />
      <Table.ScrollContainer minWidth={800}>
        <Table striped>
          <Table.Thead><Table.Tr><Table.Th>TK</Table.Th><Table.Th>Đối tượng</Table.Th><Table.Th>Loại tiền</Table.Th><Table.Th ta="right">Số dư nguyên tệ</Table.Th><Table.Th ta="right">Số dư VND</Table.Th><Table.Th ta="right">Tỷ giá ghi sổ</Table.Th></Table.Tr></Table.Thead>
          <Table.Tbody>{data.map((p, i) => (
            <Table.Tr key={i}><Table.Td>{p.account} {p.accountName}</Table.Td><Table.Td>{p.partnerCode ? `${p.partnerCode} - ${p.partnerName}` : ''}</Table.Td><Table.Td>{p.currency}</Table.Td>
              <Table.Td ta="right">{fmtFc(p.fc)}</Table.Td><Table.Td ta="right">{fmtMoney(p.vnd)}</Table.Td><Table.Td ta="right">{p.bookRate ? fmtMoney(p.bookRate) : ''}</Table.Td></Table.Tr>
          ))}</Table.Tbody>
        </Table>
      </Table.ScrollContainer>
      {data.length === 0 && <Text c="dimmed">Chưa có số dư ngoại tệ.</Text>}
    </Stack>
  );
}

function SettleTab() {
  const { can } = useAuth();
  const [preset, setPreset] = useState(PRESETS[0]);
  const [f, setF] = useState({ type: preset.type, date: today(), description: '', currency: 'USD', amountFc: 0 as number, rate: 0 as number,
    debitAccount: preset.debit as string | null, debitPartnerId: null as string | null, creditAccount: preset.credit as string | null, creditPartnerId: null as string | null, post: true });
  const [created, setCreated] = useState<{ id: string; number: string } | null>(null);
  const { data: rate } = useQuery({ queryKey: ['fx-rate-at', f.currency, f.date], queryFn: () => api<Rate | null>(`/api/fx/rates/at?currency=${f.currency}&date=${f.date}`), enabled: f.currency.length === 3 });
  useEffect(() => { if (rate) setF((x) => ({ ...x, rate: preset.rate === 'buy' ? rate.buyRate : rate.sellRate })); }, [rate, preset]);
  const input = { ...f, description: f.description || preset.label };
  const ready = f.amountFc > 0 && f.rate > 0 && !!f.debitAccount && !!f.creditAccount;
  const { data: plan, error } = useQuery({ queryKey: ['fx-plan', input], queryFn: () => api<{ lines: Line[]; debitBookRate: number | null; creditBookRate: number | null }>('/api/fx/settle/preview', { method: 'POST', json: input }), enabled: ready, retry: false });
  const save = useSave(() => api<{ id: string; number: string }>('/api/fx/settle', { method: 'POST', json: input }),
    { invalidate: [['fx-positions'], ['vouchers'], ['fx-plan']], success: 'Đã lập chứng từ', onSuccess: (v) => { setCreated(v); setF((x) => ({ ...x, amountFc: 0, description: '' })); } });

  const choose = (key: string) => {
    const p = PRESETS.find((x) => x.key === key)!;
    setPreset(p);
    setCreated(null);
    setF((x) => ({ ...x, type: p.type, debitAccount: p.debit, creditAccount: p.credit, debitPartnerId: null, creditPartnerId: null }));
  };
  return (
    <SimpleGrid cols={{ base: 1, lg: 2 }}>
      <Stack>
        <Select label="Nghiệp vụ" data={PRESETS.map((p) => ({ value: p.key, label: p.label }))} value={preset.key} onChange={(v) => v && choose(v)} allowDeselect={false} />
        <Text size="xs" c="dimmed">{preset.hint}</Text>
        <SimpleGrid cols={2}>
          <DatePickerInput label="Ngày hạch toán" valueFormat="DD/MM/YYYY" value={f.date} onChange={(v) => v && setF({ ...f, date: v })} />
          <TextInput label="Loại tiền" value={f.currency} onChange={(e) => setF({ ...f, currency: e.currentTarget.value.toUpperCase() })} />
          <NumberInput label="Số nguyên tệ" thousandSeparator="." decimalSeparator="," decimalScale={2} min={0} value={f.amountFc} onChange={(v) => setF({ ...f, amountFc: Number(v) || 0 })} />
          <NumberInput label="Tỷ giá giao dịch" thousandSeparator="." decimalSeparator="," min={0} value={f.rate} onChange={(v) => setF({ ...f, rate: Number(v) || 0 })}
            description={rate ? `Bảng tỷ giá ${fmtDate(rate.date)}: mua ${fmtMoney(rate.buyRate)}, bán ${fmtMoney(rate.sellRate)}` : 'Chưa có tỷ giá, nhập tay'} />
          <AccountSelect label="TK Nợ" value={f.debitAccount} onChange={(v) => setF({ ...f, debitAccount: v })} />
          <AccountSelect label="TK Có" value={f.creditAccount} onChange={(v) => setF({ ...f, creditAccount: v })} />
          <PartnerSelect label="Đối tượng bên Nợ" value={f.debitPartnerId} onChange={(v) => setF({ ...f, debitPartnerId: v })} />
          <PartnerSelect label="Đối tượng bên Có" value={f.creditPartnerId} onChange={(v) => setF({ ...f, creditPartnerId: v })} />
        </SimpleGrid>
        <TextInput label="Diễn giải" placeholder={preset.label} value={f.description} onChange={(e) => setF({ ...f, description: e.currentTarget.value })} />
        {can('accounting.post') && <Switch label="Ghi sổ luôn" checked={f.post} onChange={(e) => setF({ ...f, post: e.currentTarget.checked })} />}
        <Group><Button onClick={() => save.mutate()} loading={save.isPending} disabled={!ready || !plan}>Lập chứng từ</Button></Group>
        {created && <Alert color="green">Đã lập chứng từ <Anchor component={Link} to={`/chung-tu/${created.id}`}>{created.number}</Anchor>.</Alert>}
      </Stack>
      <Card withBorder>
        <Title order={5} mb="sm">Định khoản dự kiến</Title>
        {error && <Alert color="red">{(error as Error).message}</Alert>}
        {plan && (
          <>
            <Table fz="sm">
              <Table.Thead><Table.Tr><Table.Th>Nợ</Table.Th><Table.Th>Có</Table.Th><Table.Th ta="right">Nguyên tệ</Table.Th><Table.Th ta="right">VND</Table.Th><Table.Th>Ghi chú</Table.Th></Table.Tr></Table.Thead>
              <Table.Tbody>{plan.lines.map((l, i) => <Table.Tr key={i}><Table.Td>{l.debit}</Table.Td><Table.Td>{l.credit}</Table.Td><Table.Td ta="right">{l.amountFc ? fmtFc(l.amountFc) : ''}</Table.Td><Table.Td ta="right">{fmtMoney(l.amount)}</Table.Td><Table.Td>{l.note}</Table.Td></Table.Tr>)}</Table.Tbody>
            </Table>
            <Text size="xs" c="dimmed" mt="xs">
              {plan.debitBookRate != null && <>Tỷ giá ghi sổ bên Nợ: {fmtMoney(plan.debitBookRate)}. </>}
              {plan.creditBookRate != null && <>Tỷ giá ghi sổ bên Có: {fmtMoney(plan.creditBookRate)}.</>}
            </Text>
          </>
        )}
        {!ready && <Text c="dimmed" size="sm">Nhập số nguyên tệ, tỷ giá và tài khoản để xem định khoản.</Text>}
      </Card>
    </SimpleGrid>
  );
}

function RevaluationTab() {
  const { can } = useAuth();
  const [date, setDate] = useState(`${new Date().getFullYear()}-12-31`);
  const [currency, setCurrency] = useState('USD');
  const { data, error } = useQuery({ queryKey: ['fx-reval', date, currency], queryFn: () => api<Reval>(`/api/fx/revaluation?date=${date}&currency=${currency}`), retry: false, enabled: currency.length === 3 });
  const [post, setPost] = useState(true);
  const run = useSave(() => api<{ id: string; number: string }>('/api/fx/revaluation', { method: 'POST', json: { date, currency, post } }),
    { invalidate: [['fx-reval'], ['fx-positions'], ['vouchers']], success: 'Đã lập chứng từ đánh giá lại' });
  return (
    <Stack>
      <Group align="flex-end">
        <DatePickerInput label="Ngày đánh giá" valueFormat="DD/MM/YYYY" w={150} value={date} onChange={(v) => v && setDate(v)} />
        <TextInput label="Loại tiền" w={90} value={currency} onChange={(e) => setCurrency(e.currentTarget.value.toUpperCase())} />
        <SegmentedControl value={post ? 'y' : 'n'} onChange={(v) => setPost(v === 'y')} data={[{ value: 'y', label: 'Ghi sổ luôn' }, { value: 'n', label: 'Lưu nháp' }]} />
        {can('accounting.post') && <Button onClick={() => run.mutate()} loading={run.isPending} disabled={!data || data.done || data.rows.length === 0}>Lập chứng từ đánh giá lại</Button>}
      </Group>
      <Text size="xs" c="dimmed">Đánh giá lại số dư khoản mục tiền tệ có gốc ngoại tệ khi lập báo cáo tài chính: tài sản (tiền, phải thu) theo tỷ giá mua, nợ phải trả theo tỷ giá bán của ngân hàng tại ngày đánh giá. Chênh lệch ghi qua TK 413 rồi kết chuyển sang 515 (lãi) hoặc 635 (lỗ).</Text>
      {error && <Alert color="yellow">{(error as Error).message}</Alert>}
      {data && (
        <>
          {data.done && <Alert color="green">Đã đánh giá lại {data.currency} ngày {fmtDate(data.date)}.</Alert>}
          <Table striped>
            <Table.Thead><Table.Tr><Table.Th>TK</Table.Th><Table.Th>Đối tượng</Table.Th><Table.Th ta="right">Nguyên tệ</Table.Th><Table.Th ta="right">VND ghi sổ</Table.Th><Table.Th ta="right">Tỷ giá</Table.Th><Table.Th ta="right">VND đánh giá lại</Table.Th><Table.Th ta="right">Chênh lệch</Table.Th></Table.Tr></Table.Thead>
            <Table.Tbody>{data.rows.map((r, i) => (
              <Table.Tr key={i}><Table.Td>{r.account}</Table.Td><Table.Td>{r.partnerName}</Table.Td><Table.Td ta="right">{fmtFc(r.fc)}</Table.Td><Table.Td ta="right">{fmtMoney(r.vnd)}</Table.Td>
                <Table.Td ta="right">{fmtMoney(r.rate)}</Table.Td><Table.Td ta="right">{fmtMoney(r.revalued)}</Table.Td><Table.Td ta="right" c={r.diff < 0 ? 'red' : 'teal'}>{fmtMoney(r.diff)}</Table.Td></Table.Tr>
            ))}</Table.Tbody>
            <Table.Tfoot><Table.Tr fw={700}><Table.Td colSpan={6}>Lãi {fmtMoney(data.gain)} · Lỗ {fmtMoney(data.loss)} · Thuần</Table.Td><Table.Td ta="right">{fmtMoney(data.gain - data.loss)}</Table.Td></Table.Tr></Table.Tfoot>
          </Table>
          {data.rows.length === 0 && <Text c="dimmed">Không có chênh lệch cần đánh giá lại.</Text>}
        </>
      )}
    </Stack>
  );
}

export function FxPage() {
  const [params, setParams] = useSearchParams();
  const tab = params.get('tab') ?? 'settle';
  return (
    <>
      <ScreenHeader title="Ngoại tệ" screenId="fx" help="ngoai-te" />
      <Tabs value={tab} onChange={(v) => setParams(v ? { tab: v } : {})}>
        <Tabs.List mb="md">
          <Tabs.Tab value="settle">Nghiệp vụ ngoại tệ</Tabs.Tab>
          <Tabs.Tab value="positions">Số dư ngoại tệ</Tabs.Tab>
          <Tabs.Tab value="rates">Tỷ giá</Tabs.Tab>
          <Tabs.Tab value="revaluation">Đánh giá lại cuối kỳ</Tabs.Tab>
        </Tabs.List>
        <Tabs.Panel value="settle"><SettleTab /></Tabs.Panel>
        <Tabs.Panel value="positions"><PositionsTab /></Tabs.Panel>
        <Tabs.Panel value="rates"><RatesTab /></Tabs.Panel>
        <Tabs.Panel value="revaluation"><RevaluationTab /></Tabs.Panel>
      </Tabs>
    </>
  );
}
