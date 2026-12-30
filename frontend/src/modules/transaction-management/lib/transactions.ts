import type { BadgeTone } from '@/shared/components/StatusBadge/StatusBadge';
import type {
  Transaction,
  TransactionListFilter,
  TransactionStatus,
  TransactionType,
} from '../types/transaction';

export const TRANSACTION_TONES: Record<TransactionStatus, BadgeTone> = {
  Initiated: 'neutral',
  Processing: 'info',
  Completed: 'success',
  Failed: 'danger',
  Reversed: 'warning',
};

export const TYPE_LABELS: Record<TransactionType, string> = {
  Deposit: 'Deposit',
  Withdrawal: 'Withdrawal',
  Transfer: 'Transfer',
  InterbankTransfer: 'Transfer to another bank',
  InterbankReturn: 'Returned by another bank',
  Reversal: 'Reversal',
  OpeningBalance: 'Opening balance',
};

export const DEFAULT_FILTER: TransactionListFilter = {
  type: null,
  status: null,
  accountId: null,
  reference: null,
  from: null,
  to: null,
  sort: 'Date',
  descending: true,
  page: 1,
  pageSize: 20,
};

/** Where the money left from and went to. The other side of cash and interbank transactions is not an account. */
export function partiesOf(t: Transaction): { from: string; to: string } {
  const outside = t.channel === 'Branch' ? 'Cash' : t.channel === 'System' ? '—' : 'Another bank';
  return { from: t.sourceAccountMasked ?? outside, to: t.destinationAccountMasked ?? outside };
}

/** `YYYY-MM-DD` of a UTC day, `daysAgo` days before `now`. The API reports by UTC day. */
export function utcDay(daysAgo = 0, now: Date = new Date()): string {
  return new Date(now.getTime() - daysAgo * 86_400_000).toISOString().slice(0, 10);
}

/** Digits with at most two decimals, above zero. */
export function parseAmount(text: string): number | null {
  const value = Number(text);
  return /^\d+(\.\d{1,2})?$/.test(text) && value > 0 ? value : null;
}
