/** Mirrors the Transaction Management API contract (docs/05-api/transaction-management-api.md). */
export const TRANSACTION_TYPES = [
  'Deposit',
  'Withdrawal',
  'Transfer',
  'InterbankTransfer',
  'InterbankReturn',
  'Reversal',
  'OpeningBalance',
] as const;
export type TransactionType = (typeof TRANSACTION_TYPES)[number];

export const TRANSACTION_STATUSES = [
  'Completed',
  'Failed',
  'Reversed',
  'Processing',
  'Initiated',
] as const;
export type TransactionStatus = (typeof TRANSACTION_STATUSES)[number];

export interface Transaction {
  readonly transactionId: string;
  readonly reference: string;
  readonly type: TransactionType;
  readonly status: TransactionStatus;
  readonly channel: string;
  readonly sourceAccountId: string | null;
  readonly sourceAccountMasked: string | null;
  readonly destinationAccountId: string | null;
  readonly destinationAccountMasked: string | null;
  readonly amount: number;
  readonly currency: string;
  readonly destinationAmount: number;
  readonly destinationCurrency: string;
  readonly description: string | null;
  /** Null for customers. */
  readonly initiatedBy: string | null;
  readonly initiatedAtUtc: string;
  readonly completedAtUtc: string | null;
  readonly failureCode: string | null;
  readonly failureReason: string | null;
}

export interface LedgerLine {
  readonly entryId: string;
  readonly lineNumber: number;
  readonly account: string;
  readonly direction: 'Debit' | 'Credit';
  readonly amount: number;
  readonly currency: string;
  readonly balanceAfter: number | null;
  readonly description: string;
  readonly postedAtUtc: string;
}

export interface TransactionReversal {
  readonly originalTransactionId: string;
  readonly originalReference: string;
  readonly reversalTransactionId: string;
  readonly reversalReference: string;
  readonly reason: string;
  readonly reversedBy: string | null;
  readonly reversedAtUtc: string;
}

export interface TransactionAuditEntry {
  readonly action: string;
  readonly actor: string;
  readonly details: string | null;
  readonly correlationId: string | null;
  readonly occurredAtUtc: string;
}

/** `ledgerEntries` and `auditTrail` are null when the user may not see them. */
export interface TransactionDetails {
  readonly transaction: Transaction;
  readonly ledgerEntries: readonly LedgerLine[] | null;
  readonly reversal: TransactionReversal | null;
  readonly auditTrail: readonly TransactionAuditEntry[] | null;
  readonly canReverse: boolean;
}

interface AmountCount {
  readonly count: number;
  readonly amount: number;
}

export interface CurrencySummary {
  readonly currency: string;
  readonly deposits: AmountCount;
  readonly withdrawals: AmountCount;
  readonly transfers: AmountCount;
}

export interface DailySummary {
  readonly date: string;
  readonly currency: string;
  readonly deposits: number;
  readonly withdrawals: number;
  readonly transfers: number;
  readonly count: number;
}

export interface TransactionSummary {
  readonly from: string;
  readonly to: string;
  readonly totalCount: number;
  readonly successfulCount: number;
  readonly failedCount: number;
  readonly reversedCount: number;
  readonly countByStatus: Readonly<Record<string, number>>;
  readonly currencies: readonly CurrencySummary[];
  readonly byDate: readonly DailySummary[];
}

export const FLOW_PERIODS = ['Month', 'Quarter', 'Year'] as const;
export type FlowPeriod = (typeof FLOW_PERIODS)[number];

export interface CurrencyFlow {
  readonly currency: string;
  readonly credited: AmountCount;
  readonly debited: AmountCount;
  readonly net: number;
}

export interface FlowBucket {
  readonly start: string;
  readonly currency: string;
  readonly credited: number;
  readonly debited: number;
}

/** GET transactions/flow. Buckets are days for a month and months otherwise; empty ones are left out. */
export interface MoneyFlow {
  readonly period: FlowPeriod;
  readonly from: string;
  readonly to: string;
  readonly currencies: readonly CurrencyFlow[];
  readonly buckets: readonly FlowBucket[];
}

/** Whose transactions. Both null: everything the user may browse. */
export interface TransactionSubject {
  readonly customerId: string | null;
  readonly accountId: string | null;
}

export interface TransactionLimit {
  readonly type: 'Deposit' | 'Withdrawal' | 'Transfer';
  readonly currency: string;
  readonly perTransaction: number;
  readonly daily: number;
  readonly updatedBy: string;
  readonly updatedAtUtc: string;
}

export type TransactionSort = 'Date' | 'Amount' | 'Reference';

export interface TransactionListFilter {
  readonly type: TransactionType | null;
  readonly status: TransactionStatus | null;
  readonly accountId: string | null;
  /** Employees must set this or `accountId`. */
  readonly customerId?: string | null;
  readonly reference: string | null;
  readonly from: string | null;
  readonly to: string | null;
  readonly sort: TransactionSort;
  readonly descending: boolean;
  readonly page: number;
  readonly pageSize: number;
}

export type MoneyOperation = 'deposit' | 'withdraw' | 'transfer';

/** Deposits and withdrawals send `accountId`; transfers send the source and destination. */
export interface MoneyRequest {
  readonly accountId?: string;
  readonly sourceAccountId?: string;
  readonly destinationAccountId?: string;
  readonly amount: number;
  readonly currency: string;
  readonly description: string | null;
}

export const TransactionPermissions = {
  read: 'transactions.read',
  /** List without naming a customer or account: customers (their own) and auditors. */
  browse: 'transactions.browse',
  postCash: 'transactions.cash.post',
  transfer: 'transactions.transfer',
  reverse: 'transactions.reverse',
  readLimits: 'transactions.limits.read',
  manageLimits: 'transactions.limits.manage',
} as const;
