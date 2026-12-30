import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { usePermissions } from '@/core/auth';
import { errorDetail } from '@/core/http';
import {
  ACCOUNT_TYPE_NAMES,
  AccountPermissions,
  CloseAccount,
  ClosureStatus,
  useAccount,
  useAccountBalance,
} from '@/modules/account-management';
import { KpiTile } from '@/shared/components/KpiTile/KpiTile';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { cx } from '@/shared/lib/classNames';
import { formatDateTime } from '@/shared/lib/formatDateTime';
import { formatMoney } from '@/shared/lib/formatMoney';
import { useLedgerEntries } from '../../hooks/useTransfers';
import { ENTRY_LABELS } from '../../lib/status';
import { TransferPermissions } from '../../types/transfer';

const PAGE_SIZE = 20;

/** One account's balance and statement (ledger entries), newest first. Customers and staff. */
export function AccountStatementPage() {
  const { accountId } = useParams();
  const permissions = usePermissions();
  const [page, setPage] = useState(1);
  const account = useAccount(accountId);
  const balance = useAccountBalance(accountId);
  const entries = useLedgerEntries(accountId, page, PAGE_SIZE);
  const isCustomer = permissions.has(TransferPermissions.initiate);

  const back = isCustomer ? (
    <Link className="button button--secondary" to="/money/overview">
      Overview
    </Link>
  ) : permissions.has(AccountPermissions.readAny) ? (
    <Link className="button button--secondary" to={`/accounts/${accountId}`}>
      Account details
    </Link>
  ) : null;

  if (account.isError) {
    return (
      <StateMessage
        state="error"
        message={errorDetail(account.error, 'The account could not be loaded.')}
        onRetry={() => void account.refetch()}
      />
    );
  }

  const a = account.data;
  const totalPages = entries.data?.totalPages ?? 0;

  return (
    <>
      <PageHeader
        heading={a ? (ACCOUNT_TYPE_NAMES[a.accountTypeCode] ?? a.accountTypeCode) : 'Account'}
        description={
          a
            ? `Account number ${a.accountNumber} · ${a.currency} · branch ${a.branchCode}`
            : undefined
        }
        actions={
          <>
            {isCustomer && a?.status === 'Active' && (
              <Link className="button" to={`/money/send?from=${a.accountId}`}>
                Send money
              </Link>
            )}
            {back}
          </>
        }
      />

      {isCustomer && a && (
        <div style={{ marginBlockEnd: 'var(--space-5)' }}>
          <ClosureStatus account={a} />
        </div>
      )}

      <section className="grid-auto" style={{ marginBlockEnd: 'var(--space-5)' }}>
        <KpiTile
          label="Balance"
          tone="primary"
          value={
            balance.data ? formatMoney(balance.data.ledgerBalance, balance.data.currency) : '—'
          }
          hint={balance.data && `As of ${formatDateTime(balance.data.asOfUtc)}`}
        />
        <KpiTile
          label="Available to spend"
          tone="success"
          value={
            balance.data ? formatMoney(balance.data.availableBalance, balance.data.currency) : '—'
          }
        />
      </section>

      <h2 className="section-title">Statement</h2>
      {entries.isPending ? (
        <StateMessage state="loading" message="Loading statement…" />
      ) : entries.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(entries.error, 'The statement could not be loaded.')}
          onRetry={() => void entries.refetch()}
        />
      ) : entries.data.items.length === 0 ? (
        <StateMessage state="empty" message="No transactions on this account yet." />
      ) : (
        <>
          <div className="table-wrap">
            <table className="table">
              <caption className="visually-hidden">Statement</caption>
              <thead>
                <tr>
                  <th scope="col">Date</th>
                  <th scope="col">Description</th>
                  <th scope="col" style={{ textAlign: 'end' }}>
                    Amount
                  </th>
                  <th scope="col" style={{ textAlign: 'end' }}>
                    Balance
                  </th>
                </tr>
              </thead>
              <tbody>
                {entries.data.items.map((e) => (
                  <tr key={e.entryId}>
                    <td>{formatDateTime(e.postedAtUtc)}</td>
                    <td>
                      {ENTRY_LABELS[e.kind]}
                      {e.description && <div className="muted small">{e.description}</div>}
                    </td>
                    <td
                      className={cx('amount', e.amount > 0 ? 'credit' : 'debit')}
                      style={{ textAlign: 'end' }}
                    >
                      {e.amount > 0 ? '+' : ''}
                      {formatMoney(e.amount, e.currency)}
                    </td>
                    <td className="amount" style={{ textAlign: 'end' }}>
                      {formatMoney(e.balanceAfter, e.currency)}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {totalPages > 1 && (
            <nav
              className="row"
              aria-label="Pagination"
              style={{ justifyContent: 'flex-end', marginBlockStart: 'var(--space-3)' }}
            >
              <button
                type="button"
                className="button button--secondary button--small"
                disabled={page <= 1}
                onClick={() => setPage((p) => p - 1)}
              >
                Newer
              </button>
              <span className="small">
                Page {page} of {totalPages}
              </span>
              <button
                type="button"
                className="button button--secondary button--small"
                disabled={page >= totalPages}
                onClick={() => setPage((p) => p + 1)}
              >
                Older
              </button>
            </nav>
          )}
        </>
      )}

      {isCustomer && a && (
        <div style={{ marginBlockStart: 'var(--space-5)' }}>
          <CloseAccount account={a} />
        </div>
      )}
    </>
  );
}
