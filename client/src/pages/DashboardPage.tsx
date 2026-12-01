import { Alert, Anchor, Card, Group, SimpleGrid, Table, Text, Title } from '@mantine/core';
import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { api } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { ScreenHeader } from '../components/ScreenHeader';
import { fmtMoney } from '../lib/format';

type Dash = {
  at: string; cash: number; bank: number; receivable: number; payable: number; monthRevenue: number; monthExpense: number; yearRevenue: number; yearExpense: number;
  months: { month: string; revenue: number; profit: number }[]; drafts: number; newInvoices: number;
};

function Stat({ label, value, to, color }: { label: string; value: number; to?: string; color?: string }) {
  return (
    <Card withBorder padding="md">
      <Text size="sm" c="dimmed">{label}</Text>
      <Text fz={22} fw={700} c={color}>{fmtMoney(value)}</Text>
      {to && <Anchor component={Link} to={to} size="xs">Xem chi tiết</Anchor>}
    </Card>
  );
}

export function DashboardPage() {
  const { user, can } = useAuth();
  const { data } = useQuery({ queryKey: ['dashboard'], queryFn: () => api<Dash>('/api/reports/dashboard'), enabled: can('accounting.view') });
  return (
    <>
      <ScreenHeader title="Tổng quan" screenId="dashboard" help="bao-cao-tai-chinh" />
      <Text mb="md">Xin chào {user?.fullName}.</Text>
      {data && (
        <>
          {(data.drafts > 0 || data.newInvoices > 0) && (
            <Alert variant="light" color="yellow" mb="md">
              {data.drafts > 0 && <Text size="sm"><Anchor component={Link} to="/chung-tu">{data.drafts} chứng từ</Anchor> chưa ghi sổ.</Text>}
              {data.newInvoices > 0 && <Text size="sm"><Anchor component={Link} to="/hoa-don-dau-vao">{data.newInvoices} hóa đơn đầu vào</Anchor> chưa hạch toán.</Text>}
            </Alert>
          )}
          <SimpleGrid cols={{ base: 1, xs: 2, md: 4 }} mb="md">
            <Stat label="Tiền mặt" value={data.cash} to="/so-chi-tiet?tk=1111" />
            <Stat label="Tiền gửi ngân hàng" value={data.bank} to="/so-chi-tiet?tk=1121" />
            <Stat label="Phải thu khách hàng" value={data.receivable} to="/cong-no" />
            <Stat label="Phải trả nhà cung cấp" value={data.payable} to="/cong-no" />
          </SimpleGrid>
          <SimpleGrid cols={{ base: 1, md: 2 }}>
            <Card withBorder>
              <Title order={5} mb="sm">Kết quả kinh doanh</Title>
              <Table>
                <Table.Thead><Table.Tr><Table.Th /><Table.Th ta="right">Tháng này</Table.Th><Table.Th ta="right">Từ đầu năm</Table.Th></Table.Tr></Table.Thead>
                <Table.Tbody>
                  <Table.Tr><Table.Td>Doanh thu, thu nhập</Table.Td><Table.Td ta="right">{fmtMoney(data.monthRevenue)}</Table.Td><Table.Td ta="right">{fmtMoney(data.yearRevenue)}</Table.Td></Table.Tr>
                  <Table.Tr><Table.Td>Chi phí</Table.Td><Table.Td ta="right">{fmtMoney(data.monthExpense)}</Table.Td><Table.Td ta="right">{fmtMoney(data.yearExpense)}</Table.Td></Table.Tr>
                  <Table.Tr fw={700}><Table.Td>Lãi (lỗ)</Table.Td>
                    <Table.Td ta="right" c={data.monthRevenue - data.monthExpense < 0 ? 'red' : undefined}>{fmtMoney(data.monthRevenue - data.monthExpense)}</Table.Td>
                    <Table.Td ta="right" c={data.yearRevenue - data.yearExpense < 0 ? 'red' : undefined}>{fmtMoney(data.yearRevenue - data.yearExpense)}</Table.Td></Table.Tr>
                </Table.Tbody>
              </Table>
            </Card>
            <Card withBorder>
              <Group justify="space-between" mb="sm"><Title order={5}>6 tháng gần nhất</Title><Anchor component={Link} to="/bao-cao-tai-chinh" size="sm">Báo cáo tài chính</Anchor></Group>
              <Table>
                <Table.Thead><Table.Tr><Table.Th>Tháng</Table.Th><Table.Th ta="right">Doanh thu</Table.Th><Table.Th ta="right">Lợi nhuận trước thuế</Table.Th></Table.Tr></Table.Thead>
                <Table.Tbody>
                  {data.months.map((m) => (
                    <Table.Tr key={m.month}><Table.Td>{m.month}</Table.Td><Table.Td ta="right">{fmtMoney(m.revenue)}</Table.Td>
                      <Table.Td ta="right" c={m.profit < 0 ? 'red' : undefined}>{fmtMoney(m.profit)}</Table.Td></Table.Tr>
                  ))}
                </Table.Tbody>
              </Table>
            </Card>
          </SimpleGrid>
        </>
      )}
    </>
  );
}
