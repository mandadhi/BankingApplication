import type { BadgeTone } from '@/shared/components/StatusBadge/StatusBadge';
import type { AccountStatus } from '../types/account';

export const ACCOUNT_STATUS_TONES: Record<AccountStatus, BadgeTone> = {
  PendingApproval: 'warning',
  Active: 'success',
  Frozen: 'info',
  Closed: 'neutral',
  Rejected: 'danger',
};
