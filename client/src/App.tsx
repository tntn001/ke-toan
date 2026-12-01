import { Center, Loader } from '@mantine/core';
import { Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { useAuth } from './auth/AuthContext';
import { Shell } from './layout/Shell';
import { AuditPage } from './pages/AuditPage';
import { ChangePasswordPage } from './pages/ChangePasswordPage';
import { DashboardPage } from './pages/DashboardPage';
import { HelpPage } from './pages/HelpPage';
import { LoginPage } from './pages/LoginPage';
import { UsersPage } from './pages/UsersPage';
import { AccountsPage } from './pages/catalog/AccountsPage';
import { PartnersPage } from './pages/catalog/PartnersPage';
import { ProjectsPage } from './pages/catalog/ProjectsPage';
import { JournalPage } from './pages/reports/JournalPage';
import { LedgerPage } from './pages/reports/LedgerPage';
import { TrialBalancePage } from './pages/reports/TrialBalancePage';
import { CompanyPage } from './pages/settings/CompanyPage';
import { PeriodsPage } from './pages/settings/PeriodsPage';
import { OpeningBalancesPage } from './pages/vouchers/OpeningBalancesPage';
import { VoucherEditPage } from './pages/vouchers/VoucherEditPage';
import { VoucherListPage } from './pages/vouchers/VoucherListPage';
import { PurchaseInvoicesPage, SalesInvoicesPage } from './pages/invoices/InvoicesPage';
import { PartnerSummaryPage } from './pages/reports/PartnerSummaryPage';
import { EmployeesPage } from './pages/payroll/EmployeesPage';
import { LegalParamsPage } from './pages/payroll/LegalParamsPage';
import { PayrollPage } from './pages/payroll/PayrollPage';
import { LegalDocumentsPage } from './pages/legal/LegalDocumentsPage';
import { OcrPage } from './pages/ocr/OcrPage';
import { FxPage } from './pages/fx/FxPage';
import { AssetsPage } from './pages/assets/AssetsPage';
import { VatPage } from './pages/tax/VatPage';
import { FinancialStatementsPage } from './pages/reports/FinancialStatementsPage';

export function App() {
  const { user, loading } = useAuth();
  const location = useLocation();
  if (loading) return <Center mih="100vh"><Loader /></Center>;
  if (!user) return <LoginPage />;
  return (
    <Routes>
      <Route element={<Shell />}>
        <Route index element={<DashboardPage />} />
        <Route path="chung-tu" element={<VoucherListPage />} />
        <Route path="chung-tu/:id" element={<VoucherEditPage key={location.pathname} />} />
        <Route path="hoa-don-dau-vao" element={<PurchaseInvoicesPage />} />
        <Route path="hoa-don-ban-ra" element={<SalesInvoicesPage />} />
        <Route path="nhan-vien" element={<EmployeesPage />} />
        <Route path="bang-luong" element={<PayrollPage />} />
        <Route path="bang-luong/:id" element={<PayrollPage />} />
        <Route path="tham-so-phap-ly" element={<LegalParamsPage />} />
        <Route path="nhan-dang-chung-tu" element={<OcrPage />} />
        <Route path="ngoai-te" element={<FxPage />} />
        <Route path="tai-san" element={<AssetsPage />} />
        <Route path="thue-gtgt" element={<VatPage />} />
        <Route path="bao-cao-tai-chinh" element={<FinancialStatementsPage />} />
        <Route path="cong-no" element={<PartnerSummaryPage />} />
        <Route path="so-du-dau-ky" element={<OpeningBalancesPage />} />
        <Route path="bang-can-doi-tai-khoan" element={<TrialBalancePage />} />
        <Route path="so-chi-tiet" element={<LedgerPage />} />
        <Route path="nhat-ky-chung" element={<JournalPage />} />
        <Route path="khoa-so" element={<PeriodsPage />} />
        <Route path="tai-khoan" element={<AccountsPage />} />
        <Route path="doi-tuong" element={<PartnersPage />} />
        <Route path="du-an" element={<ProjectsPage />} />
        <Route path="thong-tin-don-vi" element={<CompanyPage />} />
        <Route path="nguoi-dung" element={<UsersPage />} />
        <Route path="nhat-ky" element={<AuditPage />} />
        <Route path="doi-mat-khau" element={<ChangePasswordPage />} />
        <Route path="van-ban-phap-luat" element={<LegalDocumentsPage />} />
        <Route path="huong-dan" element={<HelpPage />} />
        <Route path="huong-dan/:slug" element={<HelpPage />} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Route>
    </Routes>
  );
}
