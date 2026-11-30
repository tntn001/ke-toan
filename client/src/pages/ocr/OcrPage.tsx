import { ActionIcon, Alert, Button, Card, FileButton, Group, Image, List, Select, SimpleGrid, Stack, Table, Text, TextInput, Textarea, Title } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { IconPlus, IconScan, IconTrash } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api } from '../../api/client';
import { MoneyInput } from '../../components/Pickers';
import { ScreenHeader } from '../../components/ScreenHeader';
import { useSave } from '../../hooks/useSave';
import { fmtMoney } from '../../lib/format';

type Fields = {
  templateCode: string | null; series: string | null; number: string | null; issueDate: string | null; sellerTaxCode: string | null; sellerName: string | null;
  buyerTaxCode: string | null; totalBeforeTax: number | null; vatRate: string | null; vatAmount: number | null; totalAmount: number | null; warnings: string[];
};
type Status = { available: boolean; version: string | null; languages: string[]; pdfSupported: boolean; error: string | null };
type Line = { name: string; amount: number; vatRate: string; vatAmount: number };
type Form = { templateCode: string; series: string; number: string; issueDate: string | null; sellerTaxCode: string; sellerName: string; buyerTaxCode: string; lines: Line[] };

const RATES = ['10%', '8%', '5%', '0%', 'KCT', 'KKKNT'];
const toForm = (f: Fields): Form => ({
  templateCode: f.templateCode ?? '1', series: f.series ?? '', number: f.number ?? '', issueDate: f.issueDate, sellerTaxCode: f.sellerTaxCode ?? '',
  sellerName: f.sellerName ?? '', buyerTaxCode: f.buyerTaxCode ?? '',
  lines: [{ name: '', amount: f.totalBeforeTax ?? 0, vatRate: f.vatRate ?? '10%', vatAmount: f.vatAmount ?? 0 }],
});

export function OcrPage() {
  const nav = useNavigate();
  const { data: status } = useQuery({ queryKey: ['ocr-status'], queryFn: () => api<Status>('/api/ocr/status') });
  const [file, setFile] = useState<File | null>(null);
  const [preview, setPreview] = useState<string | null>(null);
  const [text, setText] = useState('');
  const [warnings, setWarnings] = useState<string[]>([]);
  const [form, setForm] = useState<Form | null>(null);

  useEffect(() => {
    if (!file || !file.type.startsWith('image/')) { setPreview(null); return; }
    const url = URL.createObjectURL(file);
    setPreview(url);
    return () => URL.revokeObjectURL(url);
  }, [file]);

  const recognize = useSave(async (f: File) => {
    const fd = new FormData();
    fd.append('file', f);
    return api<{ text: string; fields: Fields }>('/api/ocr', { method: 'POST', body: fd });
  }, { success: 'Đã nhận dạng xong, kiểm tra lại các trường', onSuccess: (r) => { setText(r.text); setWarnings(r.fields.warnings); setForm(toForm(r.fields)); } });
  const reparse = useSave(() => api<Fields>('/api/ocr/parse', { method: 'POST', json: { text } }),
    { success: 'Đã phân tích lại', onSuccess: (f) => { setWarnings(f.warnings); setForm(toForm(f)); } });
  const save = useSave(() => api('/api/invoices/manual', { method: 'POST', json: { ...form, fileName: file?.name } }),
    { invalidate: [['invoices']], success: 'Đã lưu hóa đơn đầu vào', onSuccess: () => nav('/hoa-don-dau-vao') });

  const set = <K extends keyof Form>(k: K, v: Form[K]) => setForm((f) => (f ? { ...f, [k]: v } : f));
  const setLine = (i: number, patch: Partial<Line>) => setForm((f) => (f ? { ...f, lines: f.lines.map((l, j) => (j === i ? { ...l, ...patch } : l)) } : f));
  const totals = form?.lines.reduce((s, l) => ({ amount: s.amount + l.amount, tax: s.tax + l.vatAmount }), { amount: 0, tax: 0 });

  return (
    <>
      <ScreenHeader title="Nhận dạng chứng từ (OCR)" screenId="ocr" help="nhan-dang-chung-tu"
        actions={<FileButton accept="image/png,image/jpeg,image/tiff,image/bmp,image/webp,application/pdf" onChange={(f) => { if (f) { setFile(f); recognize.mutate(f); } }}>
          {(props) => <Button {...props} leftSection={<IconScan size={16} />} loading={recognize.isPending} disabled={status && !status.available}>Chọn ảnh / PDF</Button>}
        </FileButton>} />
      {status && !status.available && <Alert color="red" mb="md">{status.error ?? 'Máy chủ chưa sẵn sàng OCR.'} Xem hướng dẫn để cài Tesseract.</Alert>}
      {status?.available && !status.pdfSupported && <Alert color="yellow" mb="md">Máy chủ chưa có Poppler (pdftoppm) nên chỉ nhận ảnh, chưa nhận PDF.</Alert>}
      <Text size="sm" c="dimmed" mb="md">
        Dùng cho hóa đơn giấy, bản scan hoặc ảnh chụp không có file XML. Nhận dạng chạy trên máy chủ của công ty, không gửi ảnh ra ngoài.
        Kết quả chỉ là gợi ý: luôn đối chiếu với chứng từ gốc trước khi lưu. Hóa đơn điện tử có file XML thì nhập ở màn hình Hóa đơn đầu vào để chính xác hơn.
      </Text>
      {form && (
        <SimpleGrid cols={{ base: 1, lg: 2 }}>
          <Stack>
            {preview && <Card withBorder p={4}><Image src={preview} alt="Ảnh chứng từ" mah={600} fit="contain" /></Card>}
            <Textarea label="Văn bản nhận dạng (sửa được)" autosize minRows={8} maxRows={20} value={text} onChange={(e) => setText(e.currentTarget.value)} styles={{ input: { fontFamily: 'monospace', fontSize: 12 } }} />
            <Group><Button variant="light" onClick={() => reparse.mutate()} loading={reparse.isPending}>Phân tích lại văn bản</Button></Group>
          </Stack>
          <Card withBorder>
            <Title order={5} mb="sm">Hóa đơn đầu vào</Title>
            {warnings.length > 0 && <Alert color="yellow" mb="sm"><List size="sm">{warnings.map((w) => <List.Item key={w}>{w}</List.Item>)}</List></Alert>}
            <Stack gap="xs">
              <SimpleGrid cols={{ base: 2, sm: 4 }}>
                <TextInput label="Mẫu số" value={form.templateCode} onChange={(e) => set('templateCode', e.currentTarget.value)} />
                <TextInput label="Ký hiệu" value={form.series} onChange={(e) => set('series', e.currentTarget.value)} />
                <TextInput label="Số hóa đơn" required value={form.number} onChange={(e) => set('number', e.currentTarget.value)} />
                <DatePickerInput label="Ngày hóa đơn" required valueFormat="DD/MM/YYYY" value={form.issueDate} onChange={(v) => set('issueDate', v)} />
              </SimpleGrid>
              <SimpleGrid cols={{ base: 1, sm: 2 }}>
                <TextInput label="MST người bán" required value={form.sellerTaxCode} onChange={(e) => set('sellerTaxCode', e.currentTarget.value)} />
                <TextInput label="MST người mua" value={form.buyerTaxCode} onChange={(e) => set('buyerTaxCode', e.currentTarget.value)} />
              </SimpleGrid>
              <TextInput label="Tên người bán" value={form.sellerName} onChange={(e) => set('sellerName', e.currentTarget.value)} />
              <Table mt="xs">
                <Table.Thead><Table.Tr><Table.Th>Nội dung</Table.Th><Table.Th w={150}>Tiền hàng</Table.Th><Table.Th w={100}>Thuế suất</Table.Th><Table.Th w={130}>Tiền thuế</Table.Th><Table.Th w={36} /></Table.Tr></Table.Thead>
                <Table.Tbody>
                  {form.lines.map((l, i) => (
                    <Table.Tr key={i}>
                      <Table.Td><TextInput aria-label="Nội dung" value={l.name} placeholder="Hàng hóa, dịch vụ" onChange={(e) => setLine(i, { name: e.currentTarget.value })} /></Table.Td>
                      <Table.Td><MoneyInput aria-label="Tiền hàng" value={l.amount} onChange={(v) => setLine(i, { amount: Number(v) || 0 })} /></Table.Td>
                      <Table.Td><Select aria-label="Thuế suất" data={RATES} value={l.vatRate} allowDeselect={false} onChange={(v) => v && setLine(i, { vatRate: v })} /></Table.Td>
                      <Table.Td><MoneyInput aria-label="Tiền thuế" value={l.vatAmount} onChange={(v) => setLine(i, { vatAmount: Number(v) || 0 })} /></Table.Td>
                      <Table.Td>{form.lines.length > 1 && <ActionIcon variant="subtle" color="red" onClick={() => set('lines', form.lines.filter((_, j) => j !== i))}><IconTrash size={16} /></ActionIcon>}</Table.Td>
                    </Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
              <Group justify="space-between">
                <Button variant="subtle" size="xs" leftSection={<IconPlus size={14} />} onClick={() => set('lines', [...form.lines, { name: '', amount: 0, vatRate: '10%', vatAmount: 0 }])}>Thêm dòng thuế suất khác</Button>
                <Text size="sm">Tổng thanh toán: <b>{fmtMoney((totals?.amount ?? 0) + (totals?.tax ?? 0))}</b></Text>
              </Group>
              <Group justify="flex-end" mt="sm">
                <Button onClick={() => save.mutate()} loading={save.isPending} disabled={!form.number || !form.sellerTaxCode || !form.issueDate}>Lưu thành hóa đơn đầu vào</Button>
              </Group>
            </Stack>
          </Card>
        </SimpleGrid>
      )}
    </>
  );
}
