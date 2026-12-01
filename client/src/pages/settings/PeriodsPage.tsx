import { Badge, Button, Group, Modal, NumberInput, Table, Text } from '@mantine/core';
import { modals } from '@mantine/modals';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api } from '../../api/client';
import { useAuth } from '../../auth/AuthContext';
import { ScreenHeader } from '../../components/ScreenHeader';
import { useSave } from '../../hooks/useSave';
import { fmtDateTime, fmtMoney } from '../../lib/format';

type Period = { year: number; month: number; status: 'Open' | 'Locked'; lockedAt: string | null; posted: number; drafts: number };
type PreviewLine = { description: string; debitAccount: string; creditAccount: string; amount: number };

export function PeriodsPage() {
  const { can } = useAuth();
  const nav = useNavigate();
  const [year, setYear] = useState(new Date().getFullYear());
  const [preview, setPreview] = useState<{ month: number; lines: PreviewLine[] } | null>(null);
  const { data = [] } = useQuery({ queryKey: ['periods', year], queryFn: () => api<Period[]>(`/api/periods/${year}`) });
  const inv = [['periods'], ['vouchers'], ['trial-balance']];

  const lock = useSave((m: number) => api(`/api/periods/${year}/${m}/lock`, { method: 'POST' }), { invalidate: inv, success: 'Đã khóa sổ' });
  const unlock = useSave((m: number) => api(`/api/periods/${year}/${m}/unlock`, { method: 'POST' }), { invalidate: inv, success: 'Đã mở khóa' });
  const loadPreview = useSave(async (m: number) => ({ month: m, lines: await api<PreviewLine[]>(`/api/closing/${year}/${m}`) }), { success: false, onSuccess: setPreview });
  const close = useSave((m: number) => api<{ id: string; number: string }>(`/api/closing/${year}/${m}`, { method: 'POST' }),
    { invalidate: inv, success: 'Đã tạo chứng từ kết chuyển', onSuccess: (v) => { setPreview(null); nav(`/chung-tu/${v.id}`); } });

  const confirm = (title: string, text: string, fn: () => void) => modals.openConfirmModal({ title, children: <Text size="sm">{text}</Text>, labels: { confirm: 'Đồng ý', cancel: 'Hủy' }, onConfirm: fn });

  return (
    <>
      <ScreenHeader title="Kỳ kế toán và khóa sổ" screenId="periods" help="khoa-so" />
      <Group mb="md"><NumberInput label="Năm" value={year} onChange={(v) => setYear(Number(v) || year)} w={120} min={2000} max={2100} /></Group>
      <Table.ScrollContainer minWidth={750}>
        <Table striped withTableBorder>
          <Table.Thead><Table.Tr><Table.Th>Kỳ</Table.Th><Table.Th>Trạng thái</Table.Th><Table.Th ta="right">Đã ghi sổ</Table.Th><Table.Th ta="right">Chưa ghi sổ</Table.Th><Table.Th>Khóa lúc</Table.Th><Table.Th /></Table.Tr></Table.Thead>
          <Table.Tbody>
            {data.map((p) => (
              <Table.Tr key={p.month}>
                <Table.Td fw={600}>Tháng {String(p.month).padStart(2, '0')}/{p.year}</Table.Td>
                <Table.Td>{p.status === 'Locked' ? <Badge color="gray">Đã khóa</Badge> : <Badge color="green" variant="light">Đang mở</Badge>}</Table.Td>
                <Table.Td ta="right">{p.posted}</Table.Td>
                <Table.Td ta="right">{p.drafts > 0 ? <Text c="orange" fw={600} span>{p.drafts}</Text> : 0}</Table.Td>
                <Table.Td>{fmtDateTime(p.lockedAt)}</Table.Td>
                <Table.Td>
                  <Group gap={4} justify="flex-end">
                    {p.status === 'Open' && can('accounting.post') && <Button size="compact-xs" variant="light" onClick={() => loadPreview.mutate(p.month)}>Kết chuyển</Button>}
                    {p.status === 'Open' && can('accounting.lock') && <Button size="compact-xs" variant="light" color="gray"
                      onClick={() => confirm('Khóa sổ', `Khóa sổ tháng ${p.month}/${year}? Sau khi khóa không ghi sổ, sửa, xóa chứng từ trong kỳ.`, () => lock.mutate(p.month))}>Khóa sổ</Button>}
                    {p.status === 'Locked' && can('accounting.lock') && <Button size="compact-xs" variant="subtle" color="orange"
                      onClick={() => confirm('Mở khóa sổ', `Mở khóa tháng ${p.month}/${year}? Thao tác được ghi vào nhật ký.`, () => unlock.mutate(p.month))}>Mở khóa</Button>}
                  </Group>
                </Table.Td>
              </Table.Tr>
            ))}
          </Table.Tbody>
        </Table>
      </Table.ScrollContainer>
      <Text size="xs" c="dimmed" mt="xs">Trình tự cuối tháng: ghi sổ hết chứng từ, chạy kết chuyển (tạo chứng từ KC), kiểm tra bảng cân đối tài khoản, rồi khóa sổ.</Text>

      <Modal opened={!!preview} onClose={() => setPreview(null)} title={`Kết chuyển cuối kỳ tháng ${preview?.month}/${year}`} size="xl">
        {preview && preview.lines.length === 0 && <Text>Không có số dư cần kết chuyển.</Text>}
        {preview && preview.lines.length > 0 && (
          <Table withTableBorder>
            <Table.Thead><Table.Tr><Table.Th>Diễn giải</Table.Th><Table.Th>TK Nợ</Table.Th><Table.Th>TK Có</Table.Th><Table.Th ta="right">Số tiền</Table.Th></Table.Tr></Table.Thead>
            <Table.Tbody>{preview.lines.map((l, i) => <Table.Tr key={i}><Table.Td>{l.description}</Table.Td><Table.Td>{l.debitAccount}</Table.Td><Table.Td>{l.creditAccount}</Table.Td><Table.Td ta="right">{fmtMoney(l.amount)}</Table.Td></Table.Tr>)}</Table.Tbody>
          </Table>
        )}
        <Group justify="flex-end" mt="md">
          <Button variant="default" onClick={() => setPreview(null)}>Đóng</Button>
          {preview && preview.lines.length > 0 && <Button onClick={() => close.mutate(preview.month)} loading={close.isPending}>Tạo và ghi sổ chứng từ kết chuyển</Button>}
        </Group>
      </Modal>
    </>
  );
}
