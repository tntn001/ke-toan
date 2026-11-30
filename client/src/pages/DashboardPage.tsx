import { Card, Text } from '@mantine/core';
import { useAuth } from '../auth/AuthContext';
import { ScreenHeader } from '../components/ScreenHeader';

export function DashboardPage() {
  const { user } = useAuth();
  return (
    <>
      <ScreenHeader title="Tổng quan" screenId="dashboard" help="tong-quan" />
      <Card withBorder>
        <Text>Xin chào {user?.fullName}.</Text>
      </Card>
    </>
  );
}
