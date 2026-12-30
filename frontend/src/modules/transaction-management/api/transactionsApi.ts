import { apiClient } from '@/core/http';
import type { PagedResult } from '@/shared/types/api';
import type {
  FlowPeriod,
  MoneyFlow,
  MoneyOperation,
  MoneyRequest,
  Transaction,
  TransactionDetails,
  TransactionLimit,
  TransactionListFilter,
  TransactionSubject,
  TransactionSummary,
} from '../types/transaction';

/** Typed client for /transactions. */
export const transactionsApi = {
  /** `idempotencyKey` identifies one user decision: repeating it can never move the money twice. */
  post: (operation: MoneyOperation, request: MoneyRequest, idempotencyKey: string) =>
    apiClient.post<Transaction>(`transactions/${operation}`, {
      body: request,
      headers: { 'Idempotency-Key': idempotencyKey },
    }),
  list: (filter: TransactionListFilter, signal?: AbortSignal) =>
    apiClient.get<PagedResult<Transaction>>('transactions', { params: { ...filter }, signal }),
  get: (transactionId: string, signal?: AbortSignal) =>
    apiClient.get<TransactionDetails>(`transactions/${transactionId}`, { signal }),
  reverse: (transactionId: string, reason: string) =>
    apiClient.post<Transaction>(`transactions/${transactionId}/reverse`, { body: { reason } }),
  summary: (from: string, to: string, signal?: AbortSignal) =>
    apiClient.get<TransactionSummary>('transactions/summary', { params: { from, to }, signal }),
  flow: (period: FlowPeriod, on: string, subject: TransactionSubject, signal?: AbortSignal) =>
    apiClient.get<MoneyFlow>('transactions/flow', { params: { period, on, ...subject }, signal }),
  limits: (signal?: AbortSignal) =>
    apiClient.get<TransactionLimit[]>('transactions/limits', { signal }),
  changeLimit: (type: string, currency: string, perTransaction: number, daily: number) =>
    apiClient.put<TransactionLimit>(`transactions/limits/${type}/${currency}`, {
      body: { perTransaction, daily },
    }),
};

export const transactionKeys = {
  all: ['transactions'] as const,
  list: (filter: TransactionListFilter) => ['transactions', 'list', filter] as const,
  detail: (id: string) => ['transactions', 'detail', id] as const,
  summary: (from: string, to: string) => ['transactions', 'summary', from, to] as const,
  flow: (period: FlowPeriod, on: string, subject: TransactionSubject) =>
    ['transactions', 'flow', period, on, subject] as const,
  limits: ['transactions', 'limits'] as const,
};
