import { apiClient } from '@/core/http';
import type { PagedResult } from '@/shared/types/api';
import type {
  AccountApplication,
  AccountBalance,
  AccountDetails,
  AccountListFilter,
  AccountSummary,
  AccountType,
  CreateAccountResult,
  PendingClosure,
} from '../types/account';

/** Typed client for /api/v1/accounts. Only this module calls these endpoints. */
export const accountsApi = {
  list(filter: AccountListFilter, signal?: AbortSignal): Promise<PagedResult<AccountSummary>> {
    return apiClient.get<PagedResult<AccountSummary>>('accounts', {
      params: {
        status: filter.status,
        branchCode: filter.branchCode,
        customerId: filter.customerId,
        page: filter.page,
        pageSize: filter.pageSize,
      },
      signal,
    });
  },
  get: (accountId: string, signal?: AbortSignal) =>
    apiClient.get<AccountDetails>(`accounts/${accountId}`, { signal }),
  balance: (accountId: string, signal?: AbortSignal) =>
    apiClient.get<AccountBalance>(`accounts/${accountId}/balance`, { signal }),
  types: (signal?: AbortSignal) => apiClient.get<AccountType[]>('accounts/types', { signal }),
  apply: (application: AccountApplication) =>
    apiClient.post<CreateAccountResult>('accounts/applications', { body: application }),
  approve: (accountId: string) =>
    apiClient.post<void>(`accounts/${accountId}/approve`, { body: {} }),
  reject: (accountId: string, reason: string) =>
    apiClient.post<void>(`accounts/${accountId}/reject`, { body: { reason } }),
  freeze: (accountId: string, reason: string) =>
    apiClient.post<void>(`accounts/${accountId}/freeze`, { body: { reason } }),
  unfreeze: (accountId: string, reason: string) =>
    apiClient.post<void>(`accounts/${accountId}/unfreeze`, { body: { reason } }),
  requestClosure: (accountId: string, reason: string) =>
    apiClient.post<void>(`accounts/${accountId}/closure`, { body: { reason } }),
  withdrawClosure: (accountId: string) =>
    apiClient.post<void>(`accounts/${accountId}/closure/withdraw`, { body: {} }),
  approveClosure: (accountId: string) =>
    apiClient.post<void>(`accounts/${accountId}/closure/approve`, { body: {} }),
  declineClosure: (accountId: string, reason: string) =>
    apiClient.post<void>(`accounts/${accountId}/closure/decline`, { body: { reason } }),
  closures: (signal?: AbortSignal) =>
    apiClient.get<PendingClosure[]>('accounts/closures', { signal }),
};

/** Query keys, so mutations invalidate exactly what they change. */
export const accountKeys = {
  all: ['accounts'] as const,
  list: (filter: AccountListFilter) => [...accountKeys.all, 'list', filter] as const,
  detail: (accountId: string) => [...accountKeys.all, 'detail', accountId] as const,
  balance: (accountId: string) => [...accountKeys.all, 'balance', accountId] as const,
  closures: ['accounts', 'closures'] as const,
  types: ['accounts', 'types'] as const,
};
