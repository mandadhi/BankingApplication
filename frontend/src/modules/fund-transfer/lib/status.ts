import type { BadgeTone } from '@/shared/components/StatusBadge/StatusBadge';
import type { LedgerEntryKind, Transfer, TransferStatus } from '../types/transfer';

export const TRANSFER_STATUS_TONES: Record<TransferStatus, BadgeTone> = {
  PendingReview: 'warning',
  Processing: 'info',
  Completed: 'success',
  Rejected: 'danger',
  Failed: 'danger',
  Returned: 'danger',
};

/** Plain-language labels for customers, who never see the bank's internal review states. */
export const CUSTOMER_TRANSFER_LABELS: Record<TransferStatus, string> = {
  PendingReview: 'On hold for a security check',
  Processing: 'On its way',
  Completed: 'Completed',
  Rejected: 'Declined',
  Failed: 'Failed',
  Returned: 'Returned by the other bank',
};

export const ENTRY_LABELS: Record<LedgerEntryKind, string> = {
  Deposit: 'Cash deposit',
  Withdrawal: 'Cash withdrawal',
  TransferIn: 'Money received',
  TransferOut: 'Money sent',
  InterbankOut: 'Sent to another bank',
  InterbankReturn: 'Returned by another bank',
  OpeningBalance: 'Opening balance',
  Reversal: 'Reversed transaction',
};

/** Who the money went to, in one line. */
export function recipientOf(transfer: Transfer): string {
  if (transfer.type === 'Interbank') {
    return `${transfer.beneficiaryName ?? 'Beneficiary'} · ${transfer.bankName ?? transfer.bankCode ?? ''}`;
  }
  return `${transfer.beneficiaryName ?? 'Account'} ${transfer.destinationAccountMasked ?? ''}`.trim();
}
