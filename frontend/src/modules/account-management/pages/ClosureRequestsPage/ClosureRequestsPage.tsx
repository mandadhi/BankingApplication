import { Link } from 'react-router';
import { errorDetail } from '@/core/http';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { relativeTime } from '@/shared/lib/formatDateTime';
import { usePendingClosures } from '../../hooks/useAccounts';
import { ACCOUNT_TYPE_NAMES } from '../../types/account';

/** Managers: customers who want to close an account in the branches they run. Updates live. */
export function ClosureRequestsPage() {
  const closures = usePendingClosures();

  return (
    <>
      <PageHeader
        heading="Closure requests"
        description="Customers who asked to close an account. Open one to approve or decline it."
      />
      {closures.isPending ? (
        <StateMessage state="loading" message="Loading requests…" />
      ) : closures.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(closures.error, 'Requests could not be loaded.')}
          onRetry={() => void closures.refetch()}
        />
      ) : closures.data.length === 0 ? (
        <StateMessage state="empty" message="No closure requests are waiting." />
      ) : (
        <div className="table-wrap">
          <table className="table">
            <caption className="visually-hidden">Closure requests waiting for a decision</caption>
            <thead>
              <tr>
                <th scope="col">Account</th>
                <th scope="col">Product</th>
                <th scope="col">Branch</th>
                <th scope="col">Reason</th>
                <th scope="col">Waiting</th>
                <th scope="col">
                  <span className="visually-hidden">Actions</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {closures.data.map((c) => (
                <tr key={c.accountId}>
                  <td className="mono">{c.maskedAccountNumber}</td>
                  <td>
                    {ACCOUNT_TYPE_NAMES[c.accountTypeCode] ?? c.accountTypeCode} · {c.currency}
                  </td>
                  <td>{c.branchCode}</td>
                  <td>{c.reason}</td>
                  <td>{relativeTime(c.requestedAtUtc)}</td>
                  <td>
                    <Link className="button button--small" to={`/accounts/${c.accountId}`}>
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
