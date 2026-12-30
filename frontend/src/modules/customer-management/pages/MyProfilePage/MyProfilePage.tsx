import { Link } from 'react-router';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { ACCOUNT_STATUS_TONES, ACCOUNT_TYPE_NAMES } from '@/modules/account-management';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { StatusBadge } from '@/shared/components/StatusBadge/StatusBadge';
import { formatDateTime } from '@/shared/lib/formatDateTime';
import { formatMoney } from '@/shared/lib/formatMoney';
import { CustomerProfileCard } from '../../components/CustomerProfileCard/CustomerProfileCard';
import { ProfileForm } from '../../components/ProfileForm/ProfileForm';
import { QuerySection } from '../../components/QuerySection/QuerySection';
import { RelationshipsPanel } from '../../components/RelationshipsPanel/RelationshipsPanel';
import {
  useCustomerAccounts,
  useCustomerTransactions,
  useMyProfile,
} from '../../hooks/useCustomers';
import type { CustomerProfile } from '../../types/customer';

/** Customer: everything the bank has about them in one place. New customers fill in their details here first. */
export function MyProfilePage() {
  const profile = useMyProfile();

  if (profile.isPending) {
    return <StateMessage state="loading" message="Loading your profile…" />;
  }
  if (profile.isError) {
    return (
      <StateMessage
        state="error"
        message={errorDetail(profile.error, 'Your profile could not be loaded.')}
        onRetry={() => void profile.refetch()}
      />
    );
  }

  return (
    <>
      <PageHeader
        heading="My profile"
        description={
          profile.data
            ? 'Your details, verification and accounts.'
            : 'Tell us about yourself. We need these details before you can open an account.'
        }
      />
      {profile.data ? (
        <Dashboard profile={profile.data} />
      ) : (
        <section className="card">
          <ProfileForm
            profile={null}
            onSaved={() => notifications.success('Your details were saved.')}
          />
        </section>
      )}
    </>
  );
}

function Dashboard({ profile }: { readonly profile: CustomerProfile }) {
  const accounts = useCustomerAccounts(profile.customerId);
  const transactions = useCustomerTransactions(profile.customerId);
  const closed = profile.status === 'Closed';

  return (
    <div className="stack">
      <CustomerProfileCard
        profile={profile}
        actions={
          !closed && (
            <>
              <Link className="button button--secondary" to="/customers/profile/edit">
                Edit details
              </Link>
              <Link className="button button--secondary" to="/customers/onboarding">
                Documents and verification
              </Link>
            </>
          )
        }
      />
      <QuerySection heading="Accounts" what="your accounts" query={accounts}>
        {(data) =>
          data.length === 0 ? (
            <StateMessage state="empty" message="You have no accounts yet." />
          ) : (
            <div className="table-wrap">
              <table className="table">
                <caption className="visually-hidden">Your accounts</caption>
                <thead>
                  <tr>
                    <th scope="col">Account</th>
                    <th scope="col">Product</th>
                    <th scope="col">Currency</th>
                    <th scope="col">Your role</th>
                    <th scope="col">Status</th>
                  </tr>
                </thead>
                <tbody>
                  {data.map((a) => (
                    <tr key={a.accountId}>
                      <td className="mono">{a.maskedAccountNumber}</td>
                      <td>{ACCOUNT_TYPE_NAMES[a.accountTypeCode] ?? a.accountTypeCode}</td>
                      <td>{a.currency}</td>
                      <td>{a.holderRole === 'Primary' ? 'Primary holder' : 'Joint holder'}</td>
                      <td>
                        <StatusBadge label={a.status} tone={ACCOUNT_STATUS_TONES[a.status]} />
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )
        }
      </QuerySection>
      <QuerySection
        heading="Recent transactions"
        what="recent transactions"
        query={transactions}
        actions={<Link to="/money/activity">All activity</Link>}
      >
        {(data) =>
          data.length === 0 ? (
            <StateMessage state="empty" message="No transactions yet." />
          ) : (
            <div className="table-wrap">
              <table className="table">
                <caption className="visually-hidden">Your latest transactions</caption>
                <thead>
                  <tr>
                    <th scope="col">Date</th>
                    <th scope="col">Description</th>
                    <th scope="col">Account</th>
                    <th scope="col">Amount</th>
                  </tr>
                </thead>
                <tbody>
                  {data.map((t) => (
                    <tr key={t.entryId}>
                      <td>{formatDateTime(t.postedAtUtc)}</td>
                      <td>{t.description}</td>
                      <td className="mono">{t.maskedAccountNumber}</td>
                      <td className={`amount ${t.amount < 0 ? 'debit' : 'credit'}`}>
                        {formatMoney(t.amount, t.currency)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )
        }
      </QuerySection>
      <RelationshipsPanel customerId={profile.customerId} />
    </div>
  );
}
