import { apiClient } from '@/core/http';
import type { PagedResult } from '@/shared/types/api';
import type {
  BeneficiaryLookup,
  CashRequest,
  CreateTransferRequest,
  FxQuote,
  FxRate,
  FxRates,
  LedgerEntry,
  PartnerBank,
  PartnerBankAdmin,
  Transfer,
  TransferListFilter,
} from '../types/transfer';

/** Typed client for transfers, the ledger and the cash desk. */
export const transfersApi = {
  banks: (signal?: AbortSignal) => apiClient.get<PartnerBank[]>('transfers/banks', { signal }),
  lookup: (accountNumber: string) =>
    apiClient.post<BeneficiaryLookup>('transfers/beneficiaries/lookup', {
      body: { accountNumber },
    }),
  create: (request: CreateTransferRequest) =>
    apiClient.post<Transfer>('transfers', { body: request }),
  list: (filter: TransferListFilter, signal?: AbortSignal) =>
    apiClient.get<PagedResult<Transfer>>('transfers', {
      params: {
        status: filter.status,
        type: filter.type,
        accountId: filter.accountId,
        page: filter.page,
        pageSize: filter.pageSize,
      },
      signal,
    }),
  get: (transferId: string, signal?: AbortSignal) =>
    apiClient.get<Transfer>(`transfers/${transferId}`, { signal }),
  approve: (transferId: string) =>
    apiClient.post<Transfer>(`transfers/${transferId}/approve`, { body: {} }),
  reject: (transferId: string, reason: string) =>
    apiClient.post<Transfer>(`transfers/${transferId}/reject`, { body: { reason } }),
  entries: (accountId: string, page: number, pageSize: number, signal?: AbortSignal) =>
    apiClient.get<PagedResult<LedgerEntry>>(`ledger/accounts/${accountId}/entries`, {
      params: { page, pageSize },
      signal,
    }),
  deposit: (request: CashRequest) =>
    apiClient.post<LedgerEntry>('cash/deposits', { body: request }),
  withdraw: (request: CashRequest) =>
    apiClient.post<LedgerEntry>('cash/withdrawals', { body: request }),
};

export const transferKeys = {
  all: ['transfers'] as const,
  banks: ['transfers', 'banks'] as const,
  list: (filter: TransferListFilter) => ['transfers', 'list', filter] as const,
  detail: (transferId: string) => ['transfers', 'detail', transferId] as const,
  entries: (accountId: string, page: number) => ['transfers', 'entries', accountId, page] as const,
};

/** Exchange rates and quotes (everyone), and the administrator's rate and partner-bank maintenance. */
export const fxApi = {
  rates: (signal?: AbortSignal) => apiClient.get<FxRates>('fx/rates', { signal }),
  quote: (from: string, to: string, amount: number, signal?: AbortSignal) =>
    apiClient.get<FxQuote>('fx/quote', { params: { from, to, amount }, signal }),
  setRate: (currency: string, unitsPerBase: number) =>
    apiClient.put<FxRate>(`fx/rates/${currency}`, { body: { unitsPerBase } }),
  manageBanks: (signal?: AbortSignal) =>
    apiClient.get<PartnerBankAdmin[]>('transfers/banks/manage', { signal }),
  saveBank: (code: string, name: string, isEnabled: boolean) =>
    apiClient.put<PartnerBankAdmin>(`transfers/banks/${encodeURIComponent(code)}`, {
      body: { name, isEnabled },
    }),
};

export const fxKeys = {
  rates: ['fx', 'rates'] as const,
  quote: (from: string, to: string, amount: number) => ['fx', 'quote', from, to, amount] as const,
  manageBanks: ['transfers', 'banks', 'manage'] as const,
};
