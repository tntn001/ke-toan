/**
 * Thuật ngữ kế toán. Mỗi thuật ngữ gắn với các màn hình (screen id) nơi nó xuất hiện;
 * nút "Thuật ngữ" trên một màn hình chỉ hiện các thuật ngữ của đúng màn hình đó.
 */
export type Term = { term: string; definition: string; screens: string[] };

export const GLOSSARY: Term[] = [
  { term: 'Nhật ký thao tác (audit log)', screens: ['audit'],
    definition: 'Bản ghi tự động mọi thao tác thêm, sửa, xóa, đăng nhập: ai làm, lúc nào, giá trị trước và sau. Không ai sửa được nhật ký này.' },
  { term: 'Vai trò', screens: ['users'],
    definition: 'Nhóm quyền gán cho người dùng: Quản trị, Kế toán trưởng, Kế toán viên, Nhân sự, Chỉ xem.' },
  { term: 'Kế toán trưởng', screens: ['users'],
    definition: 'Người chịu trách nhiệm tổ chức công tác kế toán; trong phần mềm có quyền khóa sổ và quản lý tham số.' },

  // ---- Chứng từ, ghi sổ
  { term: 'Chứng từ kế toán', screens: ['vouchers', 'voucher-edit'],
    definition: 'Giấy tờ chứng minh nghiệp vụ kinh tế đã phát sinh (phiếu thu, phiếu chi, hóa đơn, bảng lương...). Trong phần mềm, mỗi chứng từ gồm các dòng định khoản Nợ/Có.' },
  { term: 'Ghi sổ', screens: ['vouchers', 'voucher-edit', 'periods'],
    definition: 'Đưa chứng từ vào sổ sách. Chỉ chứng từ đã ghi sổ mới lên sổ chi tiết, bảng cân đối và báo cáo. Chứng từ chưa ghi sổ là bản nháp.' },
  { term: 'Bỏ ghi sổ', screens: ['voucher-edit'],
    definition: 'Đưa chứng từ đã ghi sổ về trạng thái nháp để sửa. Chỉ làm được khi kỳ chưa khóa.' },
  { term: 'Định khoản (Nợ/Có)', screens: ['voucher-edit', 'journal'],
    definition: 'Ghi một nghiệp vụ vào hai tài khoản: bên Nợ và bên Có với cùng số tiền. Ví dụ rút tiền gửi về quỹ: Nợ 1111 / Có 1121.' },
  { term: 'Ngày hạch toán', screens: ['voucher-edit', 'vouchers', 'ledger', 'journal'],
    definition: 'Ngày nghiệp vụ được ghi vào sổ, quyết định chứng từ thuộc kỳ nào.' },
  { term: 'Ngày chứng từ', screens: ['voucher-edit', 'journal'],
    definition: 'Ngày ghi trên giấy tờ gốc (hóa đơn, phiếu). Thường trùng ngày hạch toán.' },
  { term: 'Đối tượng', screens: ['voucher-edit', 'partners', 'opening-balances', 'ledger'],
    definition: 'Khách hàng, nhà cung cấp, nhân viên, cộng tác viên... dùng để theo dõi công nợ chi tiết trên các TK như 131, 331, 334, 141.' },
  { term: 'Phiếu thu / Phiếu chi', screens: ['vouchers', 'voucher-edit'],
    definition: 'Chứng từ thu, chi tiền mặt tại quỹ (TK 1111). Tiền gửi ngân hàng dùng Báo Có (tiền vào) và Báo Nợ (tiền ra).' },
  // ---- Danh mục
  { term: 'Hệ thống tài khoản', screens: ['accounts'],
    definition: 'Danh mục tài khoản kế toán theo Thông tư 99/2025/TT-BTC. Có thể mở thêm tài khoản chi tiết dưới tài khoản có sẵn, không đổi được số hiệu chuẩn.' },
  { term: 'Tài khoản chi tiết', screens: ['accounts', 'opening-balances'],
    definition: 'Tài khoản cấp dưới mở thêm để theo dõi chi tiết hơn, ví dụ 5112 doanh thu IAP dưới 511. Khi TK có TK con thì chỉ hạch toán vào TK con.' },
  { term: 'Tính chất tài khoản', screens: ['accounts'],
    definition: 'Dư Nợ (tài sản, chi phí), dư Có (nợ phải trả, vốn, doanh thu), lưỡng tính (131, 331... có thể dư cả hai bên theo từng đối tượng), hoặc không có số dư (loại 5–9 sau kết chuyển).' },
  { term: 'Tài khoản lưỡng tính', screens: ['accounts', 'trial-balance'],
    definition: 'TK có thể dư Nợ hoặc dư Có tùy đối tượng, ví dụ 131: khách còn nợ (dư Nợ) hoặc khách trả trước (dư Có). Bảng cân đối trình bày cả hai bên, không bù trừ.' },
  { term: 'Dự án / sản phẩm', screens: ['projects', 'voucher-edit', 'ledger'],
    definition: 'Đối tượng tập hợp doanh thu, chi phí (ví dụ từng game, từng hợp đồng hình ảnh) để biết lãi lỗ theo dự án.' },
  { term: 'Mã số thuế', screens: ['partners', 'company'],
    definition: 'Doanh nghiệp: 10 số (chi nhánh 10 số-3 số). Cá nhân từ 01/07/2025 dùng số định danh cá nhân 12 số.' },
  { term: 'Cộng tác viên (CTV)', screens: ['partners'],
    definition: 'Cá nhân làm việc theo hợp đồng dịch vụ/cộng tác. Việc tham gia BHXH, khấu trừ thuế TNCN cấu hình ở phân hệ lương.' },
  // ---- Sổ sách
  { term: 'Bảng cân đối tài khoản', screens: ['trial-balance'],
    definition: 'Bảng liệt kê số dư đầu kỳ, phát sinh Nợ/Có và số dư cuối kỳ của mọi tài khoản. Tổng Nợ luôn bằng tổng Có nếu số liệu đúng.' },
  { term: 'Số dư đầu kỳ', screens: ['trial-balance', 'ledger', 'opening-balances'],
    definition: 'Số dư của tài khoản tại thời điểm đầu kỳ báo cáo. Kỳ đầu tiên lấy từ màn hình Số dư đầu kỳ.' },
  { term: 'Phát sinh trong kỳ', screens: ['trial-balance', 'ledger'],
    definition: 'Tổng số tiền ghi Nợ và ghi Có vào tài khoản trong khoảng thời gian đang xem.' },
  { term: 'TK đối ứng', screens: ['ledger'],
    definition: 'Tài khoản ở bên còn lại của định khoản. Ví dụ Nợ 1111 / Có 5111 thì trên sổ TK 1111, TK đối ứng là 5111.' },
  { term: 'Sổ Nhật ký chung', screens: ['journal'],
    definition: 'Sổ ghi mọi nghiệp vụ đã ghi sổ theo thứ tự thời gian, kèm định khoản Nợ/Có. Là sổ tổng hợp chính theo hình thức Nhật ký chung.' },
  // ---- Kỳ kế toán
  { term: 'Khóa sổ', screens: ['periods'],
    definition: 'Chốt số liệu một tháng: sau khi khóa không ghi sổ, sửa, xóa chứng từ có ngày hạch toán trong tháng đó. Sai sót phát hiện sau thì lập chứng từ điều chỉnh ở kỳ hiện tại.' },
  { term: 'Kết chuyển cuối kỳ', screens: ['periods', 'voucher-edit'],
    definition: 'Chuyển số dư các TK doanh thu, chi phí (loại 5–8) sang TK 911 để xác định kết quả, rồi chuyển lãi/lỗ sang TK 4212. Phần mềm tự lập chứng từ KC.' },
  { term: 'TK 911 – Xác định kết quả kinh doanh', screens: ['periods'],
    definition: 'Tài khoản trung gian: bên Có nhận doanh thu, bên Nợ nhận chi phí; chênh lệch là lãi hoặc lỗ của kỳ.' },
  // ---- Đơn vị
  { term: 'Phương pháp khấu trừ thuế GTGT', screens: ['company'],
    definition: 'Thuế GTGT phải nộp = thuế đầu ra − thuế đầu vào được khấu trừ. Cần hóa đơn hợp lệ; khoản mua từ 5 triệu đồng phải thanh toán không dùng tiền mặt.' },
  { term: 'Kỳ kê khai theo quý', screens: ['company'],
    definition: 'Áp dụng cho doanh nghiệp có doanh thu năm trước từ 50 tỷ đồng trở xuống hoặc mới thành lập. Hạn nộp tờ khai: ngày cuối của tháng đầu quý sau.' },
  { term: 'Vùng lương tối thiểu', screens: ['company'],
    definition: 'Địa bàn doanh nghiệp hoạt động, quyết định mức lương tối thiểu tháng (vùng I từ 01/01/2026: 5.310.000 đồng theo NĐ 293/2025) dùng cho lương và BHTN.' },
];

export const termsFor = (screenId: string) =>
  GLOSSARY.filter((t) => t.screens.includes(screenId)).sort((a, b) => a.term.localeCompare(b.term, 'vi'));
