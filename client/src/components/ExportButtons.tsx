import { Alert, Anchor, Button, Code, Group, Modal, Stack, Text, TextInput } from '@mantine/core';
import { IconBrandGoogleDrive, IconFileSpreadsheet } from '@tabler/icons-react';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { api, download } from '../api/client';
import { useSave } from '../hooks/useSave';

const SHEET_KEY = 'ketoan.sheetUrl';
const load = () => { try { return localStorage.getItem(SHEET_KEY) ?? ''; } catch { return ''; } };
const store = (v: string) => { try { localStorage.setItem(SHEET_KEY, v); } catch { /* storage unavailable */ } };

type Status = { configured: boolean; serviceAccountEmail: string | null; error: string | null };
export const useSheetsStatus = (enabled = true) => useQuery({ queryKey: ['sheets-status'], queryFn: () => api<Status>('/api/sheets/status'), enabled, staleTime: 60_000 });

/** Hướng dẫn chia sẻ sheet / cấu hình service account, dùng chung cho xuất và nhập. */
export function SheetsStatusNote({ status }: { status?: Status }) {
  if (!status) return null;
  if (!status.configured)
    return <Alert color="yellow">{status.error} Xem hướng dẫn <Anchor component={Link} to="/huong-dan/google-sheets">Google Sheets</Anchor>.</Alert>;
  return <Text size="sm">Chia sẻ sheet cho <Code>{status.serviceAccountEmail}</Code> với quyền Người chỉnh sửa (Editor) trước khi xuất, nhập.</Text>;
}

/** Nút "Xuất Excel" và "Google Sheets" cho một API xuất bảng (API nhận thêm ?gsheet=&tab=). */
export function ExportButtons({ url, fileName, label = 'Xuất Excel', sheetsLabel = 'Google Sheets', disabled }: { url: string; fileName: string; label?: string; sheetsLabel?: string; disabled?: boolean }) {
  const [open, setOpen] = useState(false);
  const [sheet, setSheet] = useState(load);
  const defaultTab = fileName.replace(/\.xlsx$/i, '');
  const [tab, setTab] = useState(defaultTab);
  const [result, setResult] = useState<{ url: string; tab: string; rows: number } | null>(null);
  const { data: status } = useSheetsStatus(open);
  const send = useSave(() => {
    store(sheet.trim());
    const sep = url.includes('?') ? '&' : '?';
    return api<{ url: string; tab: string; rows: number }>(`${url}${sep}gsheet=${encodeURIComponent(sheet.trim())}&tab=${encodeURIComponent(tab.trim() || defaultTab)}`);
  }, { success: 'Đã ghi vào Google Sheets', onSuccess: setResult });

  return (
    <>
      <Button variant="light" disabled={disabled} leftSection={<IconFileSpreadsheet size={16} />} onClick={() => void download(url, fileName)}>{label}</Button>
      <Button variant="light" color="green" disabled={disabled} leftSection={<IconBrandGoogleDrive size={16} />} onClick={() => { setResult(null); setTab(defaultTab); setOpen(true); }}>{sheetsLabel}</Button>
      <Modal opened={open} onClose={() => setOpen(false)} title="Xuất ra Google Sheets">
        <Stack>
          <SheetsStatusNote status={status} />
          <TextInput label="Đường dẫn Google Sheet" required placeholder="https://docs.google.com/spreadsheets/d/..." value={sheet} onChange={(e) => setSheet(e.currentTarget.value)} />
          <TextInput label="Tên tab" description="Tab cùng tên sẽ bị ghi đè; chưa có thì tạo mới." value={tab} onChange={(e) => setTab(e.currentTarget.value)} />
          {result && <Alert color="green">Đã ghi {result.rows} dòng vào tab "{result.tab}". <Anchor href={result.url} target="_blank" rel="noreferrer">Mở sheet</Anchor></Alert>}
          <Group justify="flex-end"><Button onClick={() => send.mutate()} loading={send.isPending} disabled={!sheet.trim() || status?.configured === false}>Ghi vào sheet</Button></Group>
        </Stack>
      </Modal>
    </>
  );
}

/** Nút "Nhập từ Google Sheets": hỏi đường dẫn và vùng ô, rồi gọi onImport. */
export function SheetImportButton({ onImport, loading, hint }: { onImport: (spreadsheet: string, range: string) => Promise<unknown>; loading?: boolean; hint?: string }) {
  const [open, setOpen] = useState(false);
  const [sheet, setSheet] = useState(load);
  const [range, setRange] = useState('');
  const { data: status } = useSheetsStatus(open);
  return (
    <>
      <Button variant="light" color="green" leftSection={<IconBrandGoogleDrive size={16} />} onClick={() => setOpen(true)}>Nhập từ Google Sheets</Button>
      <Modal opened={open} onClose={() => setOpen(false)} title="Nhập từ Google Sheets">
        <Stack>
          <SheetsStatusNote status={status} />
          {hint && <Text size="sm" c="dimmed">{hint}</Text>}
          <TextInput label="Đường dẫn Google Sheet" required placeholder="https://docs.google.com/spreadsheets/d/..." value={sheet} onChange={(e) => setSheet(e.currentTarget.value)} />
          <TextInput label="Vùng ô" placeholder="Để trống: tab đầu tiên. Ví dụ: SoDu!A1:E500" value={range} onChange={(e) => setRange(e.currentTarget.value)} />
          <Group justify="flex-end">
            <Button loading={loading} disabled={!sheet.trim() || status?.configured === false}
              onClick={() => { store(sheet.trim()); void onImport(sheet.trim(), range.trim()).then(() => setOpen(false), () => {}); }}>Đọc dữ liệu</Button>
          </Group>
        </Stack>
      </Modal>
    </>
  );
}
