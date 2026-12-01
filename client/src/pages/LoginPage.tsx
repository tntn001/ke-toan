import { Alert, Anchor, Button, Center, Collapse, Paper, PasswordInput, Stack, Text, TextInput, Title } from '@mantine/core';
import { useDisclosure } from '@mantine/hooks';
import { useState, type FormEvent } from 'react';
import { getServerUrl, setServerUrl } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { isDesktop } from '../lib/desktop';

export function LoginPage() {
  const { login } = useAuth();
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [server, setServer] = useState(getServerUrl());
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [showServer, { toggle }] = useDisclosure(isDesktop());

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      setServerUrl(server);
      await login(username, password);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Không kết nối được máy chủ.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <Center mih="100vh" bg="gray.0" px="md">
      <Paper withBorder shadow="sm" p="xl" w={380} maw="100%">
        <form onSubmit={submit}>
          <Stack>
            <Title order={3}>Kế toán nội bộ</Title>
            <Text size="sm" c="dimmed">Đăng nhập để tiếp tục</Text>
            {error && <Alert color="red">{error}</Alert>}
            <TextInput label="Tên đăng nhập" value={username} onChange={(e) => setUsername(e.currentTarget.value)} required autoFocus autoComplete="username" />
            <PasswordInput label="Mật khẩu" value={password} onChange={(e) => setPassword(e.currentTarget.value)} required autoComplete="current-password" />
            <Button type="submit" loading={busy}>Đăng nhập</Button>
            <Anchor size="xs" onClick={toggle} component="button" type="button">Cấu hình máy chủ</Anchor>
            <Collapse expanded={showServer}>
              <TextInput label="Địa chỉ máy chủ" description={isDesktop() ? 'Máy chủ cài cùng máy: http://localhost:5080. Máy chủ trong mạng nội bộ: http://<IP máy chủ>:5080' : 'Để trống nếu dùng bản web trên cùng máy chủ. Ví dụ: http://localhost:5080'}
                value={server} onChange={(e) => setServer(e.currentTarget.value)} />
            </Collapse>
          </Stack>
        </form>
      </Paper>
    </Center>
  );
}
