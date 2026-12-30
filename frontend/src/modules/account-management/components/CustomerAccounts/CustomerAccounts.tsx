import { Link } from 'react-router';
import { usePermissions } from '@/core/auth';
import { errorDetail } from '@/core/http';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { StatusBadge } from '@/shared/components/StatusBadge/StatusBadge';
import { useAccounts } from '../../hooks/useAccounts';
import { ACCOUNT_STATUS_TONES } from '../../lib/status';
import { AccountPermissions, ACCOUNT_TYPE_NAMES } from '../../types/account';

/** Staff: the accounts of one customer, in the branches the employee serves. */
export function CustomerAccounts({ customerId }: { readonly customerId: string }) {
  const canRead = usePermissions().has(AccountPermissions.readAny);
  const accounts = useAccounts(
    { status: null, branchCode: null, customerId, page: 1, pageSize: 100 },
    { enabled: canRead },
  );
  if (!canRead) {
    return null;
  }

  return (
    <section className="card" aria-labelledby="customer-accounts-heading">
      <h2 id="customer-accounts-heading" className="section-title">
        Accounts
      </h2>
      {accounts.isPending ? (
        <StateMessage state="loading" message="Loading accounts…" />
      ) : accounts.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(accounts.error, 'Accounts could not be loaded.')}
          onRetry={() => void accounts.refetch()}
        />
      ) : accounts.data.items.length === 0 ? (
        <StateMessage state="empty" message="No accounts in your branches." />
      ) : (
        <div className="table-wrap">
          <table className="table">
            <caption className="visually-hidden">Accounts of this customer</caption>
            <thead>
              <tr>
                <th scope="col">Account</th>
                <th scope="col">Product</th>
                <th scope="col">Currency</th>
                <th scope="col">Branch</th>
                <th scope="col">Status</th>
              </tr>
            </thead>
            <tbody>
              {accounts.data.items.map((a) => (
                <tr key={a.accountId}>
                  <td className="mono">
                    <Link to={`/accounts/${a.accountId}`}>{a.maskedAccountNumber}</Link>
                  </td>
                  <td>{ACCOUNT_TYPE_NAMES[a.accountTypeCode] ?? a.accountTypeCode}</td>
                  <td>{a.currency}</td>
                  <td>{a.branchCode}</td>
                  <td>
                    <StatusBadge label={a.status} tone={ACCOUNT_STATUS_TONES[a.status]} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}
