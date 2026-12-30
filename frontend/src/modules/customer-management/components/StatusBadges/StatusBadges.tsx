import { StatusBadge, type BadgeTone } from '@/shared/components/StatusBadge/StatusBadge';
import type {
  ApplicationStatus,
  CustomerStatus,
  DocumentStatus,
  KycStatus,
} from '../../types/customer';

const KYC: Record<KycStatus, [string, BadgeTone]> = {
  Verified: ['Identity verified', 'success'],
  Pending: ['Verification pending', 'warning'],
  Rejected: ['Verification failed', 'danger'],
  Expired: ['Verification expired', 'danger'],
};
const CUSTOMER: Record<CustomerStatus, BadgeTone> = {
  Prospect: 'info',
  Active: 'success',
  Suspended: 'warning',
  Closed: 'neutral',
};
const APPLICATION: Record<ApplicationStatus, BadgeTone> = {
  Submitted: 'info',
  UnderReview: 'info',
  InformationRequested: 'warning',
  Approved: 'success',
  Rejected: 'danger',
  Withdrawn: 'neutral',
};
const DOCUMENT: Record<DocumentStatus | 'Missing', BadgeTone> = {
  Pending: 'warning',
  Verified: 'success',
  Rejected: 'danger',
  Expired: 'danger',
  Missing: 'neutral',
};

export function KycBadge({ status }: { readonly status: KycStatus }) {
  const [label, tone] = KYC[status];
  return <StatusBadge label={label} tone={tone} />;
}

export function CustomerStatusBadge({ status }: { readonly status: CustomerStatus }) {
  return <StatusBadge label={status} tone={CUSTOMER[status]} />;
}

export function ApplicationStatusBadge({ status }: { readonly status: ApplicationStatus }) {
  return <StatusBadge label={status} tone={APPLICATION[status]} />;
}

export function DocumentStatusBadge({ status }: { readonly status: DocumentStatus | 'Missing' }) {
  return <StatusBadge label={status} tone={DOCUMENT[status]} />;
}
