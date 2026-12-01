export type VoucherLine = {
  id?: string; description: string; debitAccount: string | null; creditAccount: string | null; amount: number | string;
  amountFc?: number | null; debitPartnerId: string | null; creditPartnerId: string | null; projectId: string | null;
};
export type Voucher = {
  id: string; type: string; number: string; postingDate: string; documentDate: string; description: string;
  partnerId: string | null; partnerName: string | null; currency: string; exchangeRate: number; status: 'Draft' | 'Posted';
  sourceType: string | null; lines: VoucherLine[]; createdAt: string; postedAt: string | null;
};
export type VoucherRow = {
  id: string; type: string; typeName: string; number: string; postingDate: string; description: string;
  partnerName: string | null; total: number; status: 'Draft' | 'Posted'; sourceType: string | null;
};

/** Loại chứng từ nhập tay và TK mặc định gợi ý (Nợ, Có). */
export const VOUCHER_TYPES: { value: string; label: string; debit?: string; credit?: string }[] = [
  { value: 'General', label: 'Chứng từ nghiệp vụ khác' },
  { value: 'CashReceipt', label: 'Phiếu thu', debit: '1111' },
  { value: 'CashPayment', label: 'Phiếu chi', credit: '1111' },
  { value: 'BankReceipt', label: 'Báo Có ngân hàng', debit: '1121' },
  { value: 'BankPayment', label: 'Báo Nợ ngân hàng', credit: '1121' },
  { value: 'Sale', label: 'Bán hàng, dịch vụ', debit: '131', credit: '5111' },
  { value: 'Purchase', label: 'Mua hàng, dịch vụ', credit: '331' },
];
export const typeLabel = (t: string) => VOUCHER_TYPES.find((x) => x.value === t)?.label
  ?? ({ Payroll: 'Hạch toán lương', Depreciation: 'Khấu hao, phân bổ', Closing: 'Kết chuyển cuối kỳ', FxRevaluation: 'Đánh giá lại ngoại tệ' } as Record<string, string>)[t] ?? t;
