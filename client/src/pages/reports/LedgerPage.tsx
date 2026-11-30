import { Table, Text } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { Link, useSearchParams } from 'react-router-dom';
import { api, download } from '../../api/client';
import { AccountSelect, PartnerSelect, ProjectSelect } from '../../components/Pickers';
import { ReportToolbar, monthRange, type Range } from '../../components/ReportToolbar';
import { ScreenHeader } from '../../components/ScreenHeader';
import { fmtDate, fmtMoney, isoDate } from '../../lib/format';

type Row = { postingDate: string; documentDate: string; voucherId: string; number: string; description: string; account: string; counterAccount: string; debit: number; credit: number; balance: number; partnerName: string | null };
type Result = { account: string; accountName: string; opening: number; rows: Row[]; totalDebit: number; totalCredit: number; closing: number };

/** Số dư (Nợ − Có) hiển thị dạng "Nợ x" / "Có x". */
const bal = (v: number) => (v === 0 ? '0' : v > 0 ? `Nợ ${fmtMoney(v)}` : `Có ${fmtMoney(-v)}`);

export function LedgerPage() {
  // Bộ lọc nằm trên URL để các liên kết (sổ quỹ, công nợ, bảng cân đối) mở đúng sổ.
  const [sp, setSp] = useSearchParams();
  const def = monthRange();
  const range: Range = { from: sp.get('from') ? dayjs(sp.get('from')).toDate() : def.from, to: sp.get('to') ? dayjs(sp.get('to')).toDate() : def.to };
  const account = sp.get('tk');
  const partnerId = sp.get('dt');
  const projectId = sp.get('da');
  const update = (patch: Record<string, string | null>) => {
    const n = new URLSearchParams(sp);
    if (!n.get('from')) { n.set('from', isoDate(range.from)!); n.set('to', isoDate(range.to)!); }
    Object.entries(patch).forEach(([k, v]) => (v ? n.set(k, v) : n.delete(k)));
    setSp(n, { replace: true });
  };
  const setRange = (r: Range) => update({ from: isoDate(r.from), to: isoDate(r.to) });

  const params = new URLSearchParams({ account: account ?? '', from: isoDate(range.from)!, to: isoDate(range.to)! });
  if (partnerId) params.set('partnerId', partnerId);
  if (projectId) params.set('projectId', projectId);
  const { data } = useQuery({ queryKey: ['ledger', params.toString()], queryFn: () => api<Result>(`/api/reports/ledger?${params}`), enabled: !!account });

  return (
    <>
      <ScreenHeader title={account?.startsWith('111') ? 'Sổ quỹ tiền mặt' : account?.startsWith('112') ? 'Sổ tiền gửi ngân hàng' : 'Sổ chi tiết tài khoản'} screenId="ledger" help="bao-cao-so-sach" />
      <ReportToolbar range={range} onChange={setRange} onExcel={account ? () => void download(`/api/reports/ledger?${params}&excel=true`, 'SoChiTiet.xlsx') : undefined}>
        <AccountSelect all label="Tài khoản" w={260} value={account} onChange={(v) => update({ tk: v })} />
        <PartnerSelect label="Đối tượng" w={220} value={partnerId} onChange={(v) => update({ dt: v })} />
        <ProjectSelect label="Dự án" w={200} value={projectId} onChange={(v) => update({ da: v })} />
      </ReportToolbar>
      {!account && <Text c="dimmed">Chọn tài khoản để xem sổ.</Text>}
      {data && (
        <Table.ScrollContainer minWidth={1000}>
          <Table striped highlightOnHover withTableBorder>
            <Table.Thead>
              <Table.Tr><Table.Th>Ngày HT</Table.Th><Table.Th>Số CT</Table.Th><Table.Th>Diễn giải</Table.Th><Table.Th>TK</Table.Th><Table.Th>TK đối ứng</Table.Th><Table.Th>Đối tượng</Table.Th>
                <Table.Th ta="right">Nợ</Table.Th><Table.Th ta="right">Có</Table.Th><Table.Th ta="right">Số dư</Table.Th></Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              <Table.Tr fw={600}><Table.Td colSpan={8}>Số dư đầu kỳ</Table.Td><Table.Td ta="right">{bal(data.opening)}</Table.Td></Table.Tr>
              {data.rows.map((r, i) => (
                <Table.Tr key={i}>
                  <Table.Td>{fmtDate(r.postingDate)}</Table.Td>
                  <Table.Td><Link to={`/chung-tu/${r.voucherId}`}>{r.number}</Link></Table.Td>
                  <Table.Td>{r.description}</Table.Td><Table.Td>{r.account}</Table.Td><Table.Td>{r.counterAccount}</Table.Td><Table.Td>{r.partnerName}</Table.Td>
                  <Table.Td ta="right">{r.debit ? fmtMoney(r.debit) : ''}</Table.Td><Table.Td ta="right">{r.credit ? fmtMoney(r.credit) : ''}</Table.Td>
                  <Table.Td ta="right">{bal(r.balance)}</Table.Td>
                </Table.Tr>
              ))}
            </Table.Tbody>
            <Table.Tfoot>
              <Table.Tr fw={700}><Table.Td colSpan={6}>Cộng phát sinh / Số dư cuối kỳ</Table.Td>
                <Table.Td ta="right">{fmtMoney(data.totalDebit)}</Table.Td><Table.Td ta="right">{fmtMoney(data.totalCredit)}</Table.Td><Table.Td ta="right">{bal(data.closing)}</Table.Td></Table.Tr>
            </Table.Tfoot>
          </Table>
        </Table.ScrollContainer>
      )}
    </>
  );
}
