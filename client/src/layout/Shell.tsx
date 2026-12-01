import { AppShell, Burger, Group, Menu, NavLink, ScrollArea, Text, UnstyledButton } from '@mantine/core';
import { useDisclosure } from '@mantine/hooks';
import { IconChevronDown, IconLogout, IconBook } from '@tabler/icons-react';
import { Link, Outlet, useLocation } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { NAV } from './nav';

export function Shell() {
  const [opened, { toggle, close }] = useDisclosure();
  const { user, logout, can } = useAuth();
  const { pathname, search } = useLocation();
  // Mục đang chọn: khớp cả query trước (Sổ quỹ = /so-chi-tiet?tk=1111), rồi mới khớp theo đường dẫn.
  const allItems = NAV.flatMap((g) => g.items);
  const activeTo = allItems.find((i) => i.to.includes('?') && (pathname + search).startsWith(i.to))?.to
    ?? allItems.find((i) => !i.to.includes('?') && (pathname === i.to || (i.to !== '/' && pathname.startsWith(i.to + '/'))))?.to;

  return (
    <AppShell header={{ height: 52 }} navbar={{ width: 240, breakpoint: 'sm', collapsed: { mobile: !opened } }} padding="md">
      <AppShell.Header>
        <Group h="100%" px="md" justify="space-between">
          <Group gap="sm">
            <Burger opened={opened} onClick={toggle} hiddenFrom="sm" size="sm" />
            <Text fw={700}>Kế toán nội bộ</Text>
          </Group>
          <Menu position="bottom-end">
            <Menu.Target>
              <UnstyledButton>
                <Group gap={4}>
                  <Text size="sm">{user?.fullName} · {user?.roleName}</Text>
                  <IconChevronDown size={14} />
                </Group>
              </UnstyledButton>
            </Menu.Target>
            <Menu.Dropdown>
              <Menu.Item component={Link} to="/huong-dan" leftSection={<IconBook size={14} />}>Hướng dẫn sử dụng</Menu.Item>
              <Menu.Item component={Link} to="/doi-mat-khau">Đổi mật khẩu</Menu.Item>
              <Menu.Item color="red" leftSection={<IconLogout size={14} />} onClick={() => void logout()}>Đăng xuất</Menu.Item>
            </Menu.Dropdown>
          </Menu>
        </Group>
      </AppShell.Header>
      <AppShell.Navbar p="xs">
        <ScrollArea>
          {NAV.map((g) => {
            const items = g.items.filter((i) => !i.perm || can(i.perm));
            if (items.length === 0) return null;
            return (
              <div key={g.label || 'root'}>
                {g.label && <Text size="xs" fw={700} c="dimmed" tt="uppercase" mt="sm" mb={4} px="xs">{g.label}</Text>}
                {items.map((i) => (
                  <NavLink key={i.to} component={Link} to={i.to} label={i.label} onClick={close}
                    leftSection={i.icon ? <i.icon size={16} /> : undefined}
                    active={i.to === activeTo} />
                ))}
              </div>
            );
          })}
        </ScrollArea>
      </AppShell.Navbar>
      <AppShell.Main>
        <Outlet />
      </AppShell.Main>
    </AppShell>
  );
}
