import { IconDashboard, IconHistory, IconUsers, type Icon } from '@tabler/icons-react';

export type NavItem = { label: string; to: string; icon?: Icon; perm?: string };
export type NavGroup = { label: string; items: NavItem[] };

export const NAV: NavGroup[] = [
  { label: '', items: [{ label: 'Tổng quan', to: '/', icon: IconDashboard }] },
  {
    label: 'Hệ thống',
    items: [
      { label: 'Người dùng', to: '/nguoi-dung', icon: IconUsers, perm: 'users.manage' },
      { label: 'Nhật ký thao tác', to: '/nhat-ky', icon: IconHistory, perm: 'audit.view' },
    ],
  },
];
