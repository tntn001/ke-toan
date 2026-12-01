import {
  IconBook, IconBuilding, IconCurrencyDollar, IconFileExport, IconScan, IconLicense, IconDeviceDesktop, IconReceiptTax, IconReportMoney, IconCalculator, IconGavel, IconId, IconCash, IconBuildingBank, IconReceipt, IconUserDollar, IconCalendarStats, IconDashboard, IconFileInvoice, IconFolders, IconHistory, IconListDetails,
  IconListTree, IconNotebook, IconScale, IconUsers, IconUsersGroup, IconWallet, type Icon,
} from '@tabler/icons-react';

export type NavItem = { label: string; to: string; icon?: Icon; perm?: string };
export type NavGroup = { label: string; items: NavItem[] };

export const NAV: NavGroup[] = [
  { label: '', items: [{ label: 'Tổng quan', to: '/', icon: IconDashboard }] },
  {
    label: 'Nghiệp vụ',
    items: [
      { label: 'Chứng từ kế toán', to: '/chung-tu', icon: IconFileInvoice, perm: 'accounting.view' },
      { label: 'Hóa đơn đầu vào', to: '/hoa-don-dau-vao', icon: IconReceipt, perm: 'accounting.view' },
      { label: 'Hóa đơn bán ra', to: '/hoa-don-ban-ra', icon: IconFileExport, perm: 'accounting.view' },
      { label: 'Nhận dạng chứng từ (OCR)', to: '/nhan-dang-chung-tu', icon: IconScan, perm: 'accounting.edit' },
      { label: 'Ngoại tệ, doanh thu store', to: '/ngoai-te', icon: IconCurrencyDollar, perm: 'accounting.view' },
      { label: 'TSCĐ, chi phí trả trước', to: '/tai-san', icon: IconDeviceDesktop, perm: 'accounting.view' },
      { label: 'Thuế GTGT theo quý', to: '/thue-gtgt', icon: IconReceiptTax, perm: 'accounting.view' },
      { label: 'Số dư đầu kỳ', to: '/so-du-dau-ky', icon: IconWallet, perm: 'accounting.view' },
      { label: 'Kỳ kế toán, khóa sổ', to: '/khoa-so', icon: IconCalendarStats, perm: 'accounting.view' },
    ],
  },
  {
    label: 'Lương',
    items: [
      { label: 'Nhân viên, CTV', to: '/nhan-vien', icon: IconId, perm: 'payroll.view' },
      { label: 'Bảng lương', to: '/bang-luong', icon: IconCalculator, perm: 'payroll.view' },
      { label: 'Tham số pháp lý', to: '/tham-so-phap-ly', icon: IconGavel, perm: 'payroll.view' },
    ],
  },
  {
    label: 'Sổ sách',
    items: [
      { label: 'Sổ quỹ tiền mặt', to: '/so-chi-tiet?tk=1111', icon: IconCash, perm: 'accounting.view' },
      { label: 'Sổ tiền gửi ngân hàng', to: '/so-chi-tiet?tk=1121', icon: IconBuildingBank, perm: 'accounting.view' },
      { label: 'Tổng hợp công nợ', to: '/cong-no', icon: IconUserDollar, perm: 'accounting.view' },
      { label: 'Báo cáo tài chính', to: '/bao-cao-tai-chinh', icon: IconReportMoney, perm: 'accounting.view' },
      { label: 'Bảng cân đối tài khoản', to: '/bang-can-doi-tai-khoan', icon: IconScale, perm: 'accounting.view' },
      { label: 'Sổ chi tiết tài khoản', to: '/so-chi-tiet', icon: IconNotebook, perm: 'accounting.view' },
      { label: 'Sổ Nhật ký chung', to: '/nhat-ky-chung', icon: IconBook, perm: 'accounting.view' },
    ],
  },
  {
    label: 'Danh mục',
    items: [
      { label: 'Hệ thống tài khoản', to: '/tai-khoan', icon: IconListTree, perm: 'accounting.view' },
      { label: 'Đối tượng', to: '/doi-tuong', icon: IconUsersGroup, perm: 'accounting.view' },
      { label: 'Dự án / sản phẩm', to: '/du-an', icon: IconFolders, perm: 'accounting.view' },
    ],
  },
  {
    label: 'Hệ thống',
    items: [
      { label: 'Thông tin đơn vị', to: '/thong-tin-don-vi', icon: IconBuilding },
      { label: 'Người dùng', to: '/nguoi-dung', icon: IconUsers, perm: 'users.manage' },
      { label: 'Nhật ký thao tác', to: '/nhat-ky', icon: IconHistory, perm: 'audit.view' },
      { label: 'Văn bản pháp luật', to: '/van-ban-phap-luat', icon: IconLicense },
      { label: 'Hướng dẫn sử dụng', to: '/huong-dan', icon: IconListDetails },
    ],
  },
];
