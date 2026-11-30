import { Alert, Button, FileButton, Group, List, Modal, SegmentedControl, Stack, Table, Text, TextInput } from '@mantine/core';
import { IconDownload, IconUpload } from '@tabler/icons-react';
import { useState } from 'react';
import { api, download } from '../../api/client';
import { SheetsStatusNote, useSheetsStatus } from '../../components/ExportButtons';
import { useSave } from '../../hooks/useSave';
import { fmtDate, fmtMoney } from '../../lib/format';
import { VOUCHER_TYPES } from './types';

type Result = { vouchers: number; lines: number; total: number; errors: string[]; preview: { row: number; type: string; date: string; description: string; lines: number; total: number }[]; committed: boolean };
const typeName = (t: string) => VOUCHER_TYPES.find((x) => x.value === t)?.label ?? t;
const SHEET_KEY = 'ketoan.sheetUrl';
const loadSheet = () => { try { return localStorage.getItem(SHEET_KEY) ?? ''; } catch { return ''; } };

/** Nhập chứng từ hàng loạt từ Excel hoặc Google Sheets: kiểm tra trước, lưu thành chứng từ nháp khi không còn lỗi. */
export function VoucherImportModal({ opened, onClose }: { opened: boolean; onClose: () => void }) {
  const [source, setSource] = useState<'excel' | 'sheet'>('excel');
  const [file, setFile] = useState<File | null>(null);
  const [sheet, setSheet] = useState(loadSheet);
  const [range, setRange] = useState('');
  const [result, setResult] = useState<Result | null>(null);
  const { data: status } = useSheetsStatus(opened && source === 'sheet');

  const run = useSave((commit: boolean) => {
    if (source === 'excel') {
      const fd = new FormData();
      fd.append('file', file!);
      return api<Result>(`/api/vouchers/import-excel?commit=${commit}`, { method: 'POST', body: fd });
    }
    try { localStorage.setItem(SHEET_KEY, sheet.trim()); } catch { /* storage unavailable */ }
    return api<Result>(`/api/vouchers/import-sheet?commit=${commit}`, { method: 'POST', json: { spreadsheet: sheet.trim(), range: range.trim() } });
  }, { invalidate: [['vouchers']], success: false, onSuccess: setResult });

  const ready = source === 'excel' ? !!file : !!sheet.trim() && status?.configured !== false;
  const close = () => { setResult(null); setFile(null); onClose(); };

  return (
    <Modal opened={opened} onClose={close} size="xl" title="Nhập chứng từ hàng loạt">
      <Stack>
        <Text size="sm">
          Mỗi dòng một định khoản với các cột: <b>Ngày, Loại, Số CT gốc, Diễn giải, TK Nợ, TK Có, Số tiền, Mã đối tượng Nợ, Mã đối tượng Có, Mã dự án</b>.
          Các dòng liên tiếp cùng Số CT gốc (hoặc cùng ngày, loại, diễn giải khi để trống) gộp thành một chứng từ. Chứng từ được tạo ở trạng thái nháp để bạn kiểm tra rồi ghi sổ.
        </Text>
        <Group>
          <SegmentedControl value={source} onChange={(v) => { setSource(v as typeof source); setResult(null); }} data={[{ value: 'excel', label: 'File Excel' }, { value: 'sheet', label: 'Google Sheets' }]} />
          <Button variant="subtle" leftSection={<IconDownload size={16} />} onClick={() => void download('/api/vouchers/import-template', 'MauNhapChungTu.xlsx')}>File mẫu</Button>
        </Group>
        {source === 'excel' ? (
          <Group>
            <FileButton accept=".xlsx" onChange={(f) => { setFile(f); setResult(null); }}>
              {(props) => <Button variant="light" leftSection={<IconUpload size={16} />} {...props}>Chọn file .xlsx</Button>}
            </FileButton>
            <Text size="sm">{file?.name ?? 'Chưa chọn file'}</Text>
          </Group>
        ) : (
          <>
            <SheetsStatusNote status={status} />
            <TextInput label="Đường dẫn Google Sheet" placeholder="https://docs.google.com/spreadsheets/d/..." value={sheet} onChange={(e) => { setSheet(e.currentTarget.value); setResult(null); }} />
            <TextInput label="Vùng ô" placeholder="Để trống: tab đầu tiên. Ví dụ: ChungTu!A1:J2000" value={range} onChange={(e) => { setRange(e.currentTarget.value); setResult(null); }} />
          </>
        )}
        {result && (
          result.committed
            ? <Alert color="green">Đã tạo {result.vouchers} chứng từ nháp ({result.lines} dòng, {fmtMoney(result.total)} đ).</Alert>
            : <>
              <Alert color={result.errors.length ? 'red' : 'blue'}>
                {result.errors.length
                  ? <><Text size="sm" fw={600}>{result.errors.length} lỗi, chưa lưu gì. Sửa dữ liệu rồi kiểm tra lại.</Text><List size="sm">{result.errors.slice(0, 30).map((e, i) => <List.Item key={i}>{e}</List.Item>)}</List></>
                  : <Text size="sm">Hợp lệ: {result.vouchers} chứng từ, {result.lines} dòng, tổng {fmtMoney(result.total)} đ.</Text>}
              </Alert>
              {result.preview.length > 0 && (
                <Table fz="sm" withTableBorder>
                  <Table.Thead><Table.Tr><Table.Th>Dòng</Table.Th><Table.Th>Ngày</Table.Th><Table.Th>Loại</Table.Th><Table.Th>Diễn giải</Table.Th><Table.Th ta="right">Số dòng</Table.Th><Table.Th ta="right">Số tiền</Table.Th></Table.Tr></Table.Thead>
                  <Table.Tbody>{result.preview.map((p) => <Table.Tr key={p.row}><Table.Td>{p.row}</Table.Td><Table.Td>{fmtDate(p.date)}</Table.Td><Table.Td>{typeName(p.type)}</Table.Td><Table.Td>{p.description}</Table.Td><Table.Td ta="right">{p.lines}</Table.Td><Table.Td ta="right">{fmtMoney(p.total)}</Table.Td></Table.Tr>)}</Table.Tbody>
                </Table>
              )}
            </>
        )}
        <Group justify="flex-end">
          {result?.committed
            ? <Button onClick={close}>Đóng</Button>
            : <>
              <Button variant="light" disabled={!ready} loading={run.isPending && run.variables === false} onClick={() => run.mutate(false)}>Kiểm tra</Button>
              <Button disabled={!ready || !result || result.errors.length > 0 || result.vouchers === 0} loading={run.isPending && run.variables === true} onClick={() => run.mutate(true)}>
                Tạo {result && !result.errors.length ? result.vouchers : ''} chứng từ nháp
              </Button>
            </>}
        </Group>
      </Stack>
    </Modal>
  );
}
