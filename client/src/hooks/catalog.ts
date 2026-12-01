import { useQuery } from '@tanstack/react-query';
import { api } from '../api/client';

export type Account = {
  code: string; name: string; parentCode: string | null; level: number; nature: string;
  trackPartner: boolean; trackProject: boolean; isForeignCurrency: boolean; isActive: boolean;
  isSystem: boolean; hasChildren: boolean; note: string | null;
};
export type Partner = {
  id: string; code: string; name: string; kinds: string; isOrganization: boolean; taxCode: string | null;
  idNumber: string | null; address: string | null; email: string | null; phone: string | null;
  bankAccount: string | null; bankName: string | null; country: string | null; isActive: boolean;
};
export type Project = {
  id: string; code: string; name: string; kind: string | null; customerId: string | null;
  startDate: string | null; endDate: string | null; budget: number | null; status: string; note: string | null;
};

export const useAccounts = () => useQuery({ queryKey: ['accounts'], queryFn: () => api<Account[]>('/api/accounts'), staleTime: 60_000 });
export const usePartners = () => useQuery({ queryKey: ['partners'], queryFn: () => api<Partner[]>('/api/partners'), staleTime: 30_000 });
export const useProjects = () => useQuery({ queryKey: ['projects'], queryFn: () => api<Project[]>('/api/projects'), staleTime: 30_000 });
