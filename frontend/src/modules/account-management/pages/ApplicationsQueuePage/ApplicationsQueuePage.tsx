import { Link } from 'react-router';
import { errorDetail } from '@/core/http';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { relativeTime } from '@/shared/lib/formatDateTime';
import { useAccounts } from '../../hooks/useAccounts';
import { ACCOUNT_TYPE_NAMES } from '../../types/account';

const FILTER = { status: 'PendingApproval', branchCode: null, page: 1, pageSize: 100 } as const;

/** Staff: account applications waiting for a decision in the branches they serve. Updates live. */
export function ApplicationsQueuePage() {
  const applications = useAccounts(FILTER, { live: true });

  return (
    <>
      <PageHeader
        heading="Account applications"
        description="New account requests waiting for review. The applicant can use the account once you approve it."
      />
      {applications.isPending ? (
        <StateMessage state="loading" message="Loading applications…" />
      ) : applications.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(applications.error, 'Applications could not be loaded.')}
          onRetry={() => void applications.refetch()}
        />
      ) : applications.data.items.length === 0 ? (
        <StateMessage state="empty" message="No applications are waiting. Nice work." />
      ) : (
        <div className="table-wrap">
          <table className="table">
            <caption className="visually-hidden">Applications waiting for review</caption>
            <thead>
              <tr>
                <th scope="col">Account</th>
                <th scope="col">Product</th>
                <th scope="col">Currency</th>
                <th scope="col">Branch</th>
                <th scope="col">Waiting</th>
                <th scope="col">
                  <span className="visually-hidden">Actions</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {applications.data.items.map((a) => (
                <tr key={a.accountId}>
                  <td className="mono">{a.maskedAccountNumber}</td>
                  <td>{ACCOUNT_TYPE_NAMES[a.accountTypeCode] ?? a.accountTypeCode}</td>
                  <td>{a.currency}</td>
                  <td>{a.branchCode}</td>
                  <td>{relativeTime(a.requestedAtUtc)}</td>
                  <td>
                    <Link className="button button--small" to={a.accountId}>
                      Review
                    </Link>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  );
}
