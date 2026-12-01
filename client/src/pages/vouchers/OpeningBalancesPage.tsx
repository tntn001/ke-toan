import { ActionIcon, Alert, Button, FileButton, Group, List, NumberInput, Table, Text } from '@mantine/core';
import { IconDownload, IconPlus, IconTrash, IconUpload } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import { useEffect, useMemo, useState } from 'react';
import { api, download } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { AccountSelect, MoneyInput, PartnerSelect, ProjectSelect } from '../../components/Pickers';
import { SheetImportButton } from '../../components/ExportButtons';
import { ScreenHeader } from '../../components/ScreenHeader';
import { useAccounts } from '../../hooks/catalog';
import { useSave } from '../../hooks/useSave';
import { fmtDate, fmtMoney } from '../../lib/format';

type Row = { accountCode: string | null; partnerId: string | null; projectId: string | null; debit: number | string; credit: number | string; fc?: number | string; currency?: string | null };
type Saved = { accountCode: string; partnerId: string | null; projectId: string | null; debit: number; credit: number; debitFc: number | null; creditFc: number | null; currency: string | null };

/** Số dư nguyên tệ đi cùng phía có số dư VND (TK gốc ngoại tệ, công nợ ngoại tệ). */
const fcOf = (r: Row) => {
  const fc = Number(r.fc) || 0;
  if (!fc) return {};
  return Number(r.credit) > 0 && !(Number(r.debit) > 0) ? { creditFc: fc, currency: r.currency ?? 'USD' } : { debitFc: fc, currency: r.currency ?? 'USD' };
};

export function OpeningBalancesPage() {
  const { can } = useAuth();
  const { data: accounts = [] } = useAccounts();
  const acc = useMemo(() => new Map(accounts.map((a) => [a.code, a])), [accounts]);
  const { data } = useQuery({ queryKey: ['opening-balances'], queryFn: () => api<{ items: Saved[] }>('/api/opening-balances') });
  const { data: settings } = useQuery({ queryKey: ['company'], queryFn: () => api<{ startDate: string }>('/api/settings/company') });
  const [rows, setRows] = useState<Row[]>([]);
  useEffect(() => { if (data) setRows(data.items.length ? data.items.map((x) => ({ ...x, fc: (x.debitFc || x.creditFc) ?? '' })) : [{ accountCode: null, partnerId: null, projectId: null, debit: '', credit: '' }]); }, [data]);

  const editable = can('accounting.edit');
  const set = (i: number, p: Partial<Row>) => setRows((rs) => rs.map((r, j) => (j === i ? { ...r, ...p } : r)));
  const dr = rows.reduce((s, r) => s + (Number(r.debit) || 0), 0);
  const cr = rows.reduce((s, r) => s + (Number(r.credit) || 0), 0);
  const save = useSave(() => api('/api/opening-balances', {
    method: 'PUT',
    json: rows.filter((r) => r.accountCode).map((r) => ({ accountCode: r.accountCode, partnerId: r.partnerId, projectId: r.projectId, debit: Number(r.debit) || 0, credit: Number(r.credit) || 0, ...fcOf(r) })),
  }), { invalidate: [['opening-balances'], ['trial-balance']] });
  const [importErrors, setImportErrors] = useState<string[]>([]);
  const parse = useSave(async (file: File) => {
    const fd = new FormData();
    fd.append('file', file);
    return api<{ rows: Row[]; errors: string[] }>('/api/opening-balances/parse-excel', { method: 'POST', body: fd });
  }, { success: false, onSuccess: (r) => { setRows(r.rows.length ? r.rows : rows); setImportErrors(r.errors); } });
  const parseSheet = useSave(({ spreadsheet, range }: { spreadsheet: string; range: string }) =>
    api<{ rows: Row[]; errors: string[] }>('/api/opening-balances/parse-sheet', { method: 'POST', json: { spreadsheet, range } }),
  { success: false, onSuccess: (r) => { setRows(r.rows.length ? r.rows : rows); setImportErrors(r.errors); } });

  return (
    <>
      <ScreenHeader title="Số dư đầu kỳ" screenId="opening-balances" help="so-du-dau-ky"
        actions={editable && <>
          <Button variant="subtle" leftSection={<IconDownload size={16} />} onClick={() => void download('/api/opening-balances/template', 'MauSoDuDauKy.xlsx')}>File mẫu</Button>
          <FileButton accept=".xlsx" onChange={(f) => f && parse.mutate(f)}>
            {(props) => <Button variant="light" leftSection={<IconUpload size={16} />} loading={parse.isPending} {...props}>Nhập từ Excel</Button>}
          </FileButton>
          <SheetImportButton loading={parseSheet.isPending} onImport={(spreadsheet, range) => parseSheet.mutateAsync({ spreadsheet, range })}
            hint="Sheet có dòng tiêu đề giống file mẫu: Số hiệu TK, Mã đối tượng, Mã dự án, Dư Nợ, Dư Có." />
          <Button onClick={() => save.mutate()} loading={save.isPending}>Lưu</Button>
        </>} />
      {importErrors.length > 0 && (
        <Alert color="red" variant="light" mb="md" title={`${importErrors.length} dòng lỗi không được đưa vào (các dòng hợp lệ đã thay vào bảng, bấm Lưu để ghi)`} withCloseButton onClose={() => setImportErrors([])}>
          <List size="sm">{importErrors.map((e, i) => <List.Item key={i}>{e}</List.Item>)}</List>
        </Alert>
      )}
      <Text mb="sm">Số dư tại ngày bắt đầu sử dụng phần mềm: <b>{fmtDate(settings?.startDate)}</b> (đổi ở Thông tin đơn vị). Chỉ nhập TK loại 1–4, vào TK chi tiết; TK công nợ nhập theo từng đối tượng.</Text>
      <Table.ScrollContainer minWidth={900}>
        <Table withTableBorder withColumnBorders verticalSpacing={4}>
          <Table.Thead><Table.Tr><Table.Th w={260}>Tài khoản</Table.Th><Table.Th>Đối tượng</Table.Th><Table.Th>Dự án</Table.Th><Table.Th w={170} ta="right">Dư Nợ</Table.Th><Table.Th w={170} ta="right">Dư Có</Table.Th><Table.Th w={130} ta="right">Nguyên tệ (USD)</Table.Th><Table.Th w={40} /></Table.Tr></Table.Thead>
          <Table.Tbody>
            {rows.map((r, i) => {
              const a = r.accountCode ? acc.get(r.accountCode) : undefined;
              return (
                <Table.Tr key={i}>
                  <Table.Td><AccountSelect size="xs" value={r.accountCode} disabled={!editable} onChange={(v) => set(i, { accountCode: v })} /></Table.Td>
                  <Table.Td>{a?.trackPartner && <PartnerSelect size="xs" value={r.partnerId} disabled={!editable} onChange={(v) => set(i, { partnerId: v })} />}</Table.Td>
                  <Table.Td>{a?.trackProject && <ProjectSelect size="xs" value={r.projectId} disabled={!editable} onChange={(v) => set(i, { projectId: v })} />}</Table.Td>
                  <Table.Td><MoneyInput size="xs" value={r.debit} disabled={!editable} onChange={(v) => set(i, { debit: v })} styles={{ input: { textAlign: 'right' } }} /></Table.Td>
                  <Table.Td><MoneyInput size="xs" value={r.credit} disabled={!editable} onChange={(v) => set(i, { credit: v })} styles={{ input: { textAlign: 'right' } }} /></Table.Td>
                  <Table.Td>{a && (a.isForeignCurrency || a.trackPartner) && <NumberInput size="xs" hideControls decimalScale={2} thousandSeparator="." decimalSeparator="," value={r.fc ?? ''} disabled={!editable} onChange={(v) => set(i, { fc: v })} styles={{ input: { textAlign: 'right' } }} />}</Table.Td>
                  <Table.Td>{editable && <ActionIcon variant="subtle" color="red" onClick={() => setRows((rs) => rs.filter((_, j) => j !== i))} aria-label="Xóa dòng"><IconTrash size={16} /></ActionIcon>}</Table.Td>
                </Table.Tr>
              );
            })}
          </Table.Tbody>
          <Table.Tfoot>
            <Table.Tr fw={700}>
              <Table.Td colSpan={3}>{editable && <Button size="compact-sm" variant="subtle" leftSection={<IconPlus size={14} />} onClick={() => setRows((rs) => [...rs, { accountCode: null, partnerId: null, projectId: null, debit: '', credit: '' }])}>Thêm dòng</Button>}</Table.Td>
              <Table.Td ta="right">{fmtMoney(dr)}</Table.Td><Table.Td ta="right">{fmtMoney(cr)}</Table.Td><Table.Td /><Table.Td />
            </Table.Tr>
          </Table.Tfoot>
        </Table>
      </Table.ScrollContainer>
      {dr !== cr && <Alert mt="md" color="orange" variant="light">Tổng dư Nợ và dư Có lệch {fmtMoney(Math.abs(dr - cr))}. Vẫn lưu được, nhưng bảng cân đối tài khoản sẽ không cân cho đến khi sửa.</Alert>}
      <Group mt="xs"><Text size="xs" c="dimmed">Nhập từ Excel thay toàn bộ bảng bằng các dòng trong file; dữ liệu chỉ được ghi khi bấm Lưu.</Text></Group>
    </>
  );
}
