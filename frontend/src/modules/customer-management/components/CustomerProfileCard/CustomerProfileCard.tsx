import type { ReactNode } from 'react';
import { formatDate } from '@/shared/lib/formatDate';
import type { CustomerProfile, PostalAddress } from '../../types/customer';
import { CustomerStatusBadge, KycBadge } from '../StatusBadges/StatusBadges';
import styles from './CustomerProfileCard.module.css';

interface CustomerProfileCardProps {
  readonly profile: CustomerProfile;
  readonly actions?: ReactNode;
}

const oneLine = (a: PostalAddress) => `${a.addressLine}, ${a.postalCode} ${a.city}, ${a.country}`;

/** Read-only view of a customer's personal and contact details. */
export function CustomerProfileCard({ profile, actions }: CustomerProfileCardProps) {
  const rows: [string, string | null | undefined][] = [
    ['Customer number', profile.customerNumber],
    ['Email', profile.email],
    ['Phone', profile.phone],
    ['Date of birth', formatDate(profile.dateOfBirth)],
    ['Occupation', profile.occupation],
    ['Address', oneLine(profile)],
    ['Mailing address', profile.mailingAddress && oneLine(profile.mailingAddress)],
    ['Government ID', profile.nationalIdMasked],
    ['Home branch', profile.homeBranchCode],
    ['Verified until', profile.kycExpiresOn && formatDate(profile.kycExpiresOn)],
    ['Registered', formatDate(profile.createdAtUtc)],
  ];
  return (
    <section className="card" aria-labelledby={`customer-${profile.customerId}`}>
      <div className="spread" style={{ marginBlockEnd: 'var(--space-3)' }}>
        <h2 id={`customer-${profile.customerId}`} className="section-title" style={{ margin: 0 }}>
          {profile.fullName}
        </h2>
        <div className="row">
          {profile.status && <CustomerStatusBadge status={profile.status} />}
          <KycBadge status={profile.kycStatus} />
        </div>
      </div>
      <dl className={styles.list}>
        {rows
          .filter(([, value]) => value)
          .map(([label, value]) => (
            <div key={label}>
              <dt>{label}</dt>
              <dd>{value}</dd>
            </div>
          ))}
      </dl>
      {actions && (
        <div className="row" style={{ marginBlockStart: 'var(--space-4)' }}>
          {actions}
        </div>
      )}
    </section>
  );
}
