import { Button, Group } from '@mantine/core';
import { DatePickerInput } from '@mantine/dates';
import { IconFileSpreadsheet } from '@tabler/icons-react';
import dayjs from 'dayjs';
import type { ReactNode } from 'react';

export type Range = { from: Date; to: Date };
export const monthRange = (d = new Date()): Range => ({ from: dayjs(d).startOf('month').toDate(), to: dayjs(d).endOf('month').toDate() });

export function ReportToolbar({ range, onChange, onExcel, children }: { range: Range; onChange: (r: Range) => void; onExcel?: () => void; children?: ReactNode }) {
  return (
    <Group mb="md" align="flex-end" wrap="wrap">
      <DatePickerInput label="Từ ngày" valueFormat="DD/MM/YYYY" value={range.from} onChange={(v) => v && onChange({ ...range, from: dayjs(v).toDate() })} w={150} />
      <DatePickerInput label="Đến ngày" valueFormat="DD/MM/YYYY" value={range.to} onChange={(v) => v && onChange({ ...range, to: dayjs(v).toDate() })} w={150} />
      {children}
      {onExcel && <Button variant="light" leftSection={<IconFileSpreadsheet size={16} />} onClick={onExcel}>Xuất Excel</Button>}
    </Group>
  );
}
