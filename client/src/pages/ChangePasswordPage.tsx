import { Button, Paper, PasswordInput, Stack } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useState } from 'react';
import { api } from '../api/client';
import { ScreenHeader } from '../components/ScreenHeader';

export function ChangePasswordPage() {
  const [cur, setCur] = useState('');
  const [next, setNext] = useState('');
  const [busy, setBusy] = useState(false);
  const submit = async () => {
    setBusy(true);
    try {
      await api('/api/auth/change-password', { method: 'POST', json: { currentPassword: cur, newPassword: next } });
      notifications.show({ color: 'green', message: 'Đã đổi mật khẩu' });
      setCur(''); setNext('');
    } catch (e) {
      notifications.show({ color: 'red', message: (e as Error).message });
    } finally { setBusy(false); }
  };
  return (
    <>
      <ScreenHeader title="Đổi mật khẩu" screenId="password" />
      <Paper withBorder p="md" maw={420}>
        <Stack>
          <PasswordInput label="Mật khẩu hiện tại" value={cur} onChange={(e) => setCur(e.currentTarget.value)} />
          <PasswordInput label="Mật khẩu mới" description="Tối thiểu 8 ký tự, có chữ và số" value={next} onChange={(e) => setNext(e.currentTarget.value)} />
          <Button onClick={submit} loading={busy}>Lưu</Button>
        </Stack>
      </Paper>
    </>
  );
}
