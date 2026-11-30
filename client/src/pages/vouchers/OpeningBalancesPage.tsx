import { ActionIcon, Alert, Button, Group, Table, Text } from '@mantine/core';
import { IconPlus, IconTrash } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import { useEffect, useMemo, useState } from 'react';
import { api } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { AccountSelect, MoneyInput, PartnerSelect, ProjectSelect } from '../../components/Pickers';
import { ScreenHeader } from '../../components/ScreenHeader';
import { useAccounts } from '../../hooks/catalog';
import { useSave } from '../../hooks/useSave';
import { fmtDate, fmtMoney } from '../../lib/format';

type Row = { accountCode: string | null; partnerId: string | null; projectId: string | null; debit: number | string; credit: number | string };
type Saved = { accountCode: string; partnerId: string | null; projectId: string | null; debit: number; credit: number };

export function OpeningBalancesPage() {
  const { can } = useAuth();
  const { data: accounts = [] } = useAccounts();
  const acc = useMemo(() => new Map(accounts.map((a) => [a.code, a])), [accounts]);
  const { data } = useQuery({ queryKey: ['opening-balances'], queryFn: () => api<{ items: Saved[] }>('/api/opening-balances') });
  const { data: settings } = useQuery({ queryKey: ['company'], queryFn: () => api<{ startDate: string }>('/api/settings/company') });
  const [rows, setRows] = useState<Row[]>([]);
  useEffect(() => { if (data) setRows(data.items.length ? data.items : [{ accountCode: null, partnerId: null, projectId: null, debit: '', credit: '' }]); }, [data]);

  const editable = can('accounting.edit');
  const set = (i: number, p: Partial<Row>) => setRows((rs) => rs.map((r, j) => (j === i ? { ...r, ...p } : r)));
  const dr = rows.reduce((s, r) => s + (Number(r.debit) || 0), 0);
  const cr = rows.reduce((s, r) => s + (Number(r.credit) || 0), 0);
  const save = useSave(() => api('/api/opening-balances', {
    method: 'PUT',
    json: rows.filter((r) => r.accountCode).map((r) => ({ accountCode: r.accountCode, partnerId: r.partnerId, projectId: r.projectId, debit: Number(r.debit) || 0, credit: Number(r.credit) || 0 })),
  }), { invalidate: [['opening-balances'], ['trial-balance']] });

  return (
    <>
      <ScreenHeader title="Số dư đầu kỳ" screenId="opening-balances" help="so-du-dau-ky"
        actions={editable && <Button onClick={() => save.mutate()} loading={save.isPending}>Lưu</Button>} />
      <Text mb="sm">Số dư tại ngày bắt đầu sử dụng phần mềm: <b>{fmtDate(settings?.startDate)}</b> (đổi ở Thông tin đơn vị). Chỉ nhập TK loại 1–4, vào TK chi tiết; TK công nợ nhập theo từng đối tượng.</Text>
      <Table.ScrollContainer minWidth={900}>
        <Table withTableBorder withColumnBorders verticalSpacing={4}>
          <Table.Thead><Table.Tr><Table.Th w={260}>Tài khoản</Table.Th><Table.Th>Đối tượng</Table.Th><Table.Th>Dự án</Table.Th><Table.Th w={170} ta="right">Dư Nợ</Table.Th><Table.Th w={170} ta="right">Dư Có</Table.Th><Table.Th w={40} /></Table.Tr></Table.Thead>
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
                  <Table.Td>{editable && <ActionIcon variant="subtle" color="red" onClick={() => setRows((rs) => rs.filter((_, j) => j !== i))} aria-label="Xóa dòng"><IconTrash size={16} /></ActionIcon>}</Table.Td>
                </Table.Tr>
              );
            })}
          </Table.Tbody>
          <Table.Tfoot>
            <Table.Tr fw={700}>
              <Table.Td colSpan={3}>{editable && <Button size="compact-sm" variant="subtle" leftSection={<IconPlus size={14} />} onClick={() => setRows((rs) => [...rs, { accountCode: null, partnerId: null, projectId: null, debit: '', credit: '' }])}>Thêm dòng</Button>}</Table.Td>
              <Table.Td ta="right">{fmtMoney(dr)}</Table.Td><Table.Td ta="right">{fmtMoney(cr)}</Table.Td><Table.Td />
            </Table.Tr>
          </Table.Tfoot>
        </Table>
      </Table.ScrollContainer>
      {dr !== cr && <Alert mt="md" color="orange" variant="light">Tổng dư Nợ và dư Có lệch {fmtMoney(Math.abs(dr - cr))}. Vẫn lưu được, nhưng bảng cân đối tài khoản sẽ không cân cho đến khi sửa.</Alert>}
      <Group mt="xs"><Text size="xs" c="dimmed">Nhập số dư từ file Excel sẽ có ở bản sau.</Text></Group>
    </>
  );
}
