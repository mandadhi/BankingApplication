import { Link } from 'react-router';
import { StatusBadge } from '@/shared/components/StatusBadge/StatusBadge';
import { formatDate } from '@/shared/lib/formatDate';
import { ACCOUNT_STATUS_TONES } from '../../lib/status';
import type { AccountSummary } from '../../types/account';
import styles from './AccountTable.module.css';

interface AccountTableProps {
  readonly accounts: readonly AccountSummary[];
  /** When set, the account number links to this path. */
  readonly linkTo?: (account: AccountSummary) => string;
}

/** Presentational table of account summaries. */
export function AccountTable({ accounts, linkTo }: AccountTableProps) {
  return (
    <div className="table-wrap">
      <table className="table">
        <caption className="visually-hidden">Accounts</caption>
        <thead>
          <tr>
            <th scope="col">Account</th>
            <th scope="col">Type</th>
            <th scope="col">Currency</th>
            <th scope="col">Branch</th>
            <th scope="col">Status</th>
            <th scope="col">Requested</th>
          </tr>
        </thead>
        <tbody>
          {accounts.map((account) => (
            <tr key={account.accountId}>
              <td className={styles.mono}>
                {linkTo ? (
                  <Link to={linkTo(account)}>{account.maskedAccountNumber}</Link>
                ) : (
                  account.maskedAccountNumber
                )}
              </td>
              <td>{account.accountTypeCode}</td>
              <td>{account.currency}</td>
              <td>{account.branchCode}</td>
              <td>
                <StatusBadge label={account.status} tone={ACCOUNT_STATUS_TONES[account.status]} />
              </td>
              <td>{formatDate(account.requestedAtUtc)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
