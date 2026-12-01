export const CONTRACT_TYPES = [
  { value: 'Indefinite', label: 'HĐLĐ không xác định thời hạn' },
  { value: 'Fixed', label: 'HĐLĐ xác định thời hạn' },
  { value: 'Probation', label: 'Thử việc' },
  { value: 'Service', label: 'Cộng tác viên / dịch vụ' },
];
export const PIT_METHODS = [
  { value: 'Progressive', label: 'Lũy tiến, có giảm trừ gia cảnh' },
  { value: 'Flat', label: 'Khấu trừ cố định (10%)' },
  { value: 'None', label: 'Không khấu trừ (có cam kết)' },
];
export const contractLabel = (v: string) => CONTRACT_TYPES.find((x) => x.value === v)?.label ?? v;
