import { NumberInput, Select, type NumberInputProps, type SelectProps } from '@mantine/core';
import { useMemo } from 'react';
import { useAccounts, usePartners, useProjects } from '../hooks/catalog';

type Base = Omit<SelectProps, 'data' | 'value' | 'onChange'> & { value: string | null; onChange: (v: string | null) => void };

/** Chọn tài khoản: mặc định chỉ tài khoản hạch toán được (không có TK con, đang dùng). */
export function AccountSelect({ value, onChange, all = false, ...rest }: Base & { all?: boolean }) {
  const { data = [] } = useAccounts();
  const options = useMemo(
    () => data.filter((a) => all || (!a.hasChildren && a.isActive)).map((a) => ({ value: a.code, label: `${a.code} - ${a.name}` })),
    [data, all],
  );
  return <Select searchable clearable data={options} value={value} onChange={onChange} nothingFoundMessage="Không có" comboboxProps={{ width: 360, position: 'bottom-start' }} {...rest} />;
}

export function PartnerSelect({ value, onChange, ...rest }: Base) {
  const { data = [] } = usePartners();
  const options = useMemo(() => data.filter((p) => p.isActive || p.id === value).map((p) => ({ value: p.id, label: `${p.code} - ${p.name}` })), [data, value]);
  return <Select searchable clearable data={options} value={value} onChange={onChange} nothingFoundMessage="Không có" comboboxProps={{ width: 320, position: 'bottom-start' }} {...rest} />;
}

export function ProjectSelect({ value, onChange, ...rest }: Base) {
  const { data = [] } = useProjects();
  const options = useMemo(() => data.map((p) => ({ value: p.id, label: `${p.code} - ${p.name}` })), [data]);
  return <Select searchable clearable data={options} value={value} onChange={onChange} nothingFoundMessage="Không có" comboboxProps={{ width: 320, position: 'bottom-start' }} {...rest} />;
}

/** Ô nhập tiền VND: phân cách hàng nghìn bằng dấu chấm, không có phần lẻ. */
export function MoneyInput(props: NumberInputProps) {
  return <NumberInput thousandSeparator="." decimalSeparator="," decimalScale={0} allowNegative={false} hideControls {...props} />;
}
