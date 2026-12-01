import dayjs from 'dayjs';

const vnd = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 0 });
const num = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 4 });

/** 1234567 -> "1.234.567" */
export const fmtMoney = (v: number | string | null | undefined) =>
  v === null || v === undefined || v === '' ? '' : vnd.format(Number(v));

export const fmtNumber = (v: number | string | null | undefined) =>
  v === null || v === undefined || v === '' ? '' : num.format(Number(v));

export const fmtDate = (v: string | Date | null | undefined) => (v ? dayjs(v).format('DD/MM/YYYY') : '');
export const fmtDateTime = (v: string | Date | null | undefined) => (v ? dayjs(v).format('DD/MM/YYYY HH:mm') : '');

/** ISO date (yyyy-MM-dd) for API payloads. */
export const isoDate = (v: Date | string | null | undefined) => (v ? dayjs(v).format('YYYY-MM-DD') : null);
