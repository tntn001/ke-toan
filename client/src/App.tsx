import { Center, Loader } from '@mantine/core';
import { Navigate, Route, Routes } from 'react-router-dom';
import { useAuth } from './auth/AuthContext';
import { Shell } from './layout/Shell';
import { AuditPage } from './pages/AuditPage';
import { ChangePasswordPage } from './pages/ChangePasswordPage';
import { DashboardPage } from './pages/DashboardPage';
import { HelpPage } from './pages/HelpPage';
import { LoginPage } from './pages/LoginPage';
import { UsersPage } from './pages/UsersPage';

export function App() {
  const { user, loading } = useAuth();
  if (loading) return <Center mih="100vh"><Loader /></Center>;
  if (!user) return <LoginPage />;
  return (
    <Routes>
      <Route element={<Shell />}>
        <Route index element={<DashboardPage />} />
        <Route path="nguoi-dung" element={<UsersPage />} />
        <Route path="nhat-ky" element={<AuditPage />} />
        <Route path="doi-mat-khau" element={<ChangePasswordPage />} />
        <Route path="huong-dan" element={<HelpPage />} />
        <Route path="huong-dan/:slug" element={<HelpPage />} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Route>
    </Routes>
  );
}
