import { describe, expect, it } from 'vitest';
import { fmtDate, fmtMoney, isoDate } from './format';

describe('format', () => {
  it('formats VND with dot thousands separator', () => {
    expect(fmtMoney(1234567)).toBe('1.234.567');
    expect(fmtMoney(null)).toBe('');
  });
  it('formats dates as dd/MM/yyyy and ISO', () => {
    expect(fmtDate('2026-01-31')).toBe('31/01/2026');
    expect(isoDate(new Date(2026, 0, 31))).toBe('2026-01-31');
  });
});
