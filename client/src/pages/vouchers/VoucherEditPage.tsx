import { ActionIcon, Alert, Badge, Button, Group, Paper, Select, SimpleGrid, Table, Text, TextInput } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { modals } from '@mantine/modals';
import { IconPlus, IconTrash } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import dayjs from 'dayjs';
import { useEffect, useMemo, useState } from 'react';
import { useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { api } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { AccountSelect, MoneyInput, PartnerSelect, ProjectSelect } from '../../components/Pickers';
import { ScreenHeader } from '../../components/ScreenHeader';
import { useAccounts, usePartners } from '../../hooks/catalog';
import { useSave } from '../../hooks/useSave';
import { fmtDateTime, fmtMoney, isoDate } from '../../lib/format';
import { VOUCHER_TYPES, typeLabel, type Voucher, type VoucherLine } from './types';

type Header = { type: string; postingDate: string; documentDate: string; description: string; partnerId: string | null; partnerName: string };

const newLine = (h: Header, prev?: VoucherLine): VoucherLine => {
  const t = VOUCHER_TYPES.find((x) => x.value === h.type);
  return {
    description: prev?.description ?? h.description ?? '', debitAccount: prev?.debitAccount && t?.debit ? prev.debitAccount : t?.debit ?? null,
    creditAccount: prev?.creditAccount && t?.credit ? prev.creditAccount : t?.credit ?? null, amount: '',
    debitPartnerId: null, creditPartnerId: null, projectId: prev?.projectId ?? null,
  };
};

export function VoucherEditPage() {
  const { id } = useParams();
  const isNew = !id || id === 'moi';
  const [sp] = useSearchParams();
  const nav = useNavigate();
  const { can } = useAuth();
  const { data: accounts = [] } = useAccounts();
  const { data: partners = [] } = usePartners();
  const acc = useMemo(() => new Map(accounts.map((a) => [a.code, a])), [accounts]);

  const { data: existing } = useQuery({ queryKey: ['voucher', id], queryFn: () => api<Voucher>(`/api/vouchers/${id}`), enabled: !isNew });
  const today = isoDate(new Date())!;
  const [h, setH] = useState<Header>({ type: sp.get('loai') ?? 'General', postingDate: today, documentDate: today, description: '', partnerId: null, partnerName: '' });
  const [lines, setLines] = useState<VoucherLine[]>(() => [newLine({ type: sp.get('loai') ?? 'General' } as Header)]);

  useEffect(() => {
    if (!existing) return;
    setH({ type: existing.type, postingDate: existing.postingDate, documentDate: existing.documentDate, description: existing.description, partnerId: existing.partnerId, partnerName: existing.partnerName ?? '' });
    setLines(existing.lines.map((l) => ({ ...l })));
  }, [existing]);

  const posted = existing?.status === 'Posted';
  const readOnly = posted || !can('accounting.edit') || existing?.type === 'Closing' || !!existing?.sourceType;
  const total = lines.reduce((s, l) => s + (Number(l.amount) || 0), 0);
  const setLine = (i: number, patch: Partial<VoucherLine>) => setLines((ls) => ls.map((l, j) => (j === i ? { ...l, ...patch } : l)));
  const needsPartner = (code: string | null) => !!code && !!acc.get(code)?.trackPartner;
  const needsProject = (code: string | null) => !!code && !!acc.get(code)?.trackProject;
  const showPartnerCols = lines.some((l) => needsPartner(l.debitAccount) || needsPartner(l.creditAccount));
  const showProjectCol = lines.some((l) => needsProject(l.debitAccount) || needsProject(l.creditAccount) || l.projectId);

  const onPartner = (pid: string | null) => {
    const p = partners.find((x) => x.id === pid);
    setH((x) => ({ ...x, partnerId: pid, partnerName: p?.name ?? x.partnerName }));
    // Gán đối tượng cho các dòng có TK theo dõi đối tượng mà chưa chọn.
    setLines((ls) => ls.map((l) => ({
      ...l,
      debitPartnerId: l.debitPartnerId ?? (needsPartner(l.debitAccount) ? pid : null),
      creditPartnerId: l.creditPartnerId ?? (needsPartner(l.creditAccount) ? pid : null),
    })));
  };

  const body = (post: boolean) => ({
    type: h.type, postingDate: h.postingDate, documentDate: h.documentDate, description: h.description.trim(),
    partnerId: h.partnerId, partnerName: h.partnerName.trim() || null, currency: null, exchangeRate: null, post,
    lines: lines.filter((l) => l.debitAccount || l.creditAccount || Number(l.amount)).map((l) => ({
      description: (l.description ?? '').trim() || h.description.trim(), debitAccount: l.debitAccount ?? '', creditAccount: l.creditAccount ?? '',
      amount: Number(l.amount) || 0, amountFc: null,
      debitPartnerId: needsPartner(l.debitAccount) ? l.debitPartnerId ?? h.partnerId : null,
      creditPartnerId: needsPartner(l.creditAccount) ? l.creditPartnerId ?? h.partnerId : null,
      projectId: l.projectId,
    })),
  });
  const inv = [['vouchers'], ['voucher', id], ['periods']];
  const save = useSave(async (post: boolean) => isNew
    ? api<Voucher>('/api/vouchers', { method: 'POST', json: body(post) })
    : api<Voucher>(`/api/vouchers/${id}`, { method: 'PUT', json: body(post) }),
  { invalidate: inv, onSuccess: (v) => { if (isNew) nav(`/chung-tu/${v.id}`, { replace: true }); } });
  const post = useSave(() => api(`/api/vouchers/${id}/post`, { method: 'POST' }), { invalidate: inv, success: 'Đã ghi sổ' });
  const unpost = useSave(() => api(`/api/vouchers/${id}/unpost`, { method: 'POST' }), { invalidate: inv, success: 'Đã bỏ ghi sổ' });
  const del = useSave(() => api(`/api/vouchers/${id}`, { method: 'DELETE' }), { invalidate: [['vouchers']], success: 'Đã xóa', onSuccess: () => nav('/chung-tu') });
  const confirmDelete = () => modals.openConfirmModal({
    title: 'Xóa chứng từ', children: <Text size="sm">Xóa chứng từ {existing?.number}? Thao tác được ghi vào nhật ký.</Text>,
    labels: { confirm: 'Xóa', cancel: 'Hủy' }, confirmProps: { color: 'red' }, onConfirm: () => del.mutate(),
  });

  const title = isNew ? `Thêm ${typeLabel(h.type).toLowerCase()}` : `${typeLabel(h.type)} ${existing?.number ?? ''}`;
  return (
    <>
      <ScreenHeader title={title} screenId="voucher-edit" help="chung-tu"
        actions={<>
          {!isNew && existing && (posted ? <Badge color="green" size="lg" variant="light">Đã ghi sổ</Badge> : <Badge color="yellow" size="lg" variant="light">Chưa ghi sổ</Badge>)}
          <Button variant="default" onClick={() => nav('/chung-tu')}>Danh sách</Button>
        </>} />
      <Paper withBorder p="md" mb="md">
        <SimpleGrid cols={{ base: 1, sm: 2, md: 4 }}>
          <Select label="Loại chứng từ" data={VOUCHER_TYPES.some((t) => t.value === h.type) ? VOUCHER_TYPES : [...VOUCHER_TYPES, { value: h.type, label: typeLabel(h.type) }]} value={h.type} disabled={!isNew} allowDeselect={false} onChange={(v) => setH({ ...h, type: v ?? 'General' })} />
          <DatePickerInput label="Ngày hạch toán" valueFormat="DD/MM/YYYY" value={h.postingDate} disabled={readOnly}
            onChange={(v) => v && setH({ ...h, postingDate: v, documentDate: h.documentDate === h.postingDate ? v : h.documentDate })} />
          <DatePickerInput label="Ngày chứng từ" valueFormat="DD/MM/YYYY" value={h.documentDate} disabled={readOnly} onChange={(v) => v && setH({ ...h, documentDate: v })} />
          <TextInput label="Số chứng từ" value={existing?.number ?? ''} placeholder="Tự sinh khi lưu" disabled />
          <PartnerSelect label="Đối tượng" value={h.partnerId} disabled={readOnly} onChange={onPartner} />
          <TextInput label={h.type.startsWith('Cash') ? (h.type === 'CashReceipt' ? 'Người nộp tiền' : 'Người nhận tiền') : 'Tên đối tượng'}
            value={h.partnerName} disabled={readOnly} onChange={(e) => setH({ ...h, partnerName: e.currentTarget.value })} />
          <TextInput label="Diễn giải" required value={h.description} disabled={readOnly} style={{ gridColumn: 'span 2' }}
            onChange={(e) => {
              const d = e.currentTarget.value;
              setLines((ls) => ls.map((l) => (l.description === h.description ? { ...l, description: d } : l)));
              setH({ ...h, description: d });
            }} />
        </SimpleGrid>
      </Paper>

      <Table.ScrollContainer minWidth={showPartnerCols ? 1250 : 900}>
        <Table withTableBorder withColumnBorders verticalSpacing={4}>
          <Table.Thead>
            <Table.Tr>
              <Table.Th w={36}>#</Table.Th><Table.Th miw={240}>Diễn giải</Table.Th><Table.Th w={190}>TK Nợ</Table.Th><Table.Th w={190}>TK Có</Table.Th>
              <Table.Th w={160} ta="right">Số tiền</Table.Th>
              {showPartnerCols && <><Table.Th w={200}>Đối tượng Nợ</Table.Th><Table.Th w={200}>Đối tượng Có</Table.Th></>}
              {showProjectCol && <Table.Th w={180}>Dự án</Table.Th>}
              {!readOnly && <Table.Th w={40} />}
            </Table.Tr>
          </Table.Thead>
          <Table.Tbody>
            {lines.map((l, i) => (
              <Table.Tr key={i}>
                <Table.Td>{i + 1}</Table.Td>
                <Table.Td><TextInput size="xs" aria-label={`Diễn giải dòng ${i + 1}`} value={l.description} disabled={readOnly} onChange={(e) => setLine(i, { description: e.currentTarget.value })} /></Table.Td>
                <Table.Td><AccountSelect size="xs" aria-label={`TK Nợ dòng ${i + 1}`} value={l.debitAccount} disabled={readOnly} onChange={(v) => setLine(i, { debitAccount: v, debitPartnerId: needsPartner(v) ? l.debitPartnerId ?? h.partnerId : null })} /></Table.Td>
                <Table.Td><AccountSelect size="xs" aria-label={`TK Có dòng ${i + 1}`} value={l.creditAccount} disabled={readOnly} onChange={(v) => setLine(i, { creditAccount: v, creditPartnerId: needsPartner(v) ? l.creditPartnerId ?? h.partnerId : null })} /></Table.Td>
                <Table.Td><MoneyInput size="xs" aria-label={`Số tiền dòng ${i + 1}`} value={l.amount} disabled={readOnly} onChange={(v) => setLine(i, { amount: v })} styles={{ input: { textAlign: 'right' } }} /></Table.Td>
                {showPartnerCols && <>
                  <Table.Td>{needsPartner(l.debitAccount) && <PartnerSelect size="xs" value={l.debitPartnerId} disabled={readOnly} onChange={(v) => setLine(i, { debitPartnerId: v })} />}</Table.Td>
                  <Table.Td>{needsPartner(l.creditAccount) && <PartnerSelect size="xs" value={l.creditPartnerId} disabled={readOnly} onChange={(v) => setLine(i, { creditPartnerId: v })} />}</Table.Td>
                </>}
                {showProjectCol && <Table.Td><ProjectSelect size="xs" value={l.projectId} disabled={readOnly} onChange={(v) => setLine(i, { projectId: v })} /></Table.Td>}
                {!readOnly && (
                  <Table.Td>
                    <ActionIcon variant="subtle" color="red" disabled={lines.length === 1} onClick={() => setLines((ls) => ls.filter((_, j) => j !== i))} aria-label="Xóa dòng"><IconTrash size={16} /></ActionIcon>
                  </Table.Td>
                )}
              </Table.Tr>
            ))}
          </Table.Tbody>
          <Table.Tfoot>
            <Table.Tr>
              <Table.Td colSpan={4}>
                {!readOnly && <Button size="compact-sm" variant="subtle" leftSection={<IconPlus size={14} />} onClick={() => setLines((ls) => [...ls, newLine(h, ls[ls.length - 1])])}>Thêm dòng</Button>}
              </Table.Td>
              <Table.Td ta="right" fw={700}>{fmtMoney(total)}</Table.Td>
              <Table.Td colSpan={10} />
            </Table.Tr>
          </Table.Tfoot>
        </Table>
      </Table.ScrollContainer>

      {posted && <Alert mt="md" color="green" variant="light">Ghi sổ lúc {fmtDateTime(existing?.postedAt)}. Muốn sửa phải bỏ ghi sổ (chỉ khi kỳ chưa khóa); kỳ đã khóa thì lập chứng từ điều chỉnh.</Alert>}
      {existing?.sourceType && <Alert mt="md" variant="light">Chứng từ do phần mềm sinh từ {existing.sourceType === 'Invoice' ? 'hóa đơn' : existing.sourceType === 'PayrollRun' ? 'bảng lương' : 'kết chuyển cuối kỳ'}. Muốn sửa: bỏ ghi sổ, xóa chứng từ, sửa ở nguồn rồi lập lại.</Alert>}

      <Group justify="space-between" mt="md">
        <Group>
          {!isNew && !posted && can('accounting.edit') && <Button color="red" variant="subtle" onClick={confirmDelete} loading={del.isPending}>Xóa</Button>}
        </Group>
        <Group>
          {!readOnly && <Button variant="default" onClick={() => save.mutate(false)} loading={save.isPending}>Lưu nháp</Button>}
          {!readOnly && can('accounting.post') && <Button onClick={() => save.mutate(true)} loading={save.isPending}>Lưu và ghi sổ</Button>}
          {!isNew && posted && can('accounting.post') && <Button variant="light" color="orange" onClick={() => unpost.mutate()} loading={unpost.isPending}>Bỏ ghi sổ</Button>}
          {!isNew && !posted && (existing?.type === 'Closing' || !!existing?.sourceType) && can('accounting.post') && <Button onClick={() => post.mutate()} loading={post.isPending}>Ghi sổ</Button>}
        </Group>
      </Group>
      {isNew && <Text size="xs" c="dimmed" mt="xs">Kỳ {dayjs(h.postingDate).format('MM/YYYY')}. Số chứng từ được cấp khi lưu.</Text>}
    </>
  );
}
