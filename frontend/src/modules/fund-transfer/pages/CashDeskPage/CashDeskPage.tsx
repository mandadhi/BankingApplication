import { useMemo, useState, type FormEvent } from 'react';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { ACCOUNT_TYPE_NAMES, useAccountBalance, useAccounts } from '@/modules/account-management';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { cx } from '@/shared/lib/classNames';
import { formatMoney } from '@/shared/lib/formatMoney';
import { useCashPosting } from '../../hooks/useTransfers';
import type { LedgerEntry } from '../../types/transfer';
import styles from './CashDeskPage.module.css';

const ACCOUNTS = { status: 'Active', branchCode: null, page: 1, pageSize: 100 } as const;

/** Teller cash desk: deposits and withdrawals over the counter for active accounts in the branch. */
export function CashDeskPage() {
  const accounts = useAccounts(ACCOUNTS);
  const posting = useCashPosting();
  const [search, setSearch] = useState('');
  const [accountId, setAccountId] = useState<string | null>(null);
  const [kind, setKind] = useState<'deposit' | 'withdrawal'>('deposit');
  const [amount, setAmount] = useState('');
  const [narrative, setNarrative] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [last, setLast] = useState<LedgerEntry | null>(null);

  const matches = useMemo(() => {
    const term = search.trim().toLowerCase();
    const items = accounts.data?.items ?? [];
    return term
      ? items.filter(
          (a) =>
            a.maskedAccountNumber.endsWith(term) ||
            a.customerId.toLowerCase().startsWith(term) ||
            a.branchCode.toLowerCase() === term,
        )
      : items;
  }, [accounts.data, search]);
  const selected = accounts.data?.items.find((a) => a.accountId === accountId) ?? null;
  const balance = useAccountBalance(selected?.accountId);
  const value = Number(amount);
  const valid = selected !== null && /^\d+(\.\d{1,2})?$/.test(amount) && value > 0;

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!selected || !valid) {
      return;
    }
    setError(null);
    try {
      const entry = await posting.mutateAsync({
        kind,
        request: {
          accountId: selected.accountId,
          amount: value,
          narrative: narrative.trim() || null,
        },
      });
      setLast(entry);
      setAmount('');
      setNarrative('');
      notifications.success(
        `${kind === 'deposit' ? 'Deposit' : 'Withdrawal'} of ${formatMoney(value, selected.currency)} posted.`,
      );
    } catch (e) {
      setError(errorDetail(e, 'The transaction could not be posted.'));
    }
  }

  return (
    <>
      <PageHeader
        heading="Cash desk"
        description="Post cash deposits and withdrawals for customers at the counter."
      />
      <div className={styles.layout}>
        <section className="card stack" aria-labelledby="find-heading">
          <h2 id="find-heading" className="section-title">
            1. Find the account
          </h2>
          <div className="field">
            <label htmlFor="account-search">Last digits of the account, or customer id</label>
            <input
              id="account-search"
              type="search"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
          </div>
          {accounts.isPending ? (
            <StateMessage state="loading" message="Loading accounts…" />
          ) : accounts.isError ? (
            <StateMessage
              state="error"
              message={errorDetail(accounts.error, 'Accounts could not be loaded.')}
              onRetry={() => void accounts.refetch()}
            />
          ) : matches.length === 0 ? (
            <StateMessage state="empty" message="No active account matches." />
          ) : (
            <ul className={styles.results} aria-label="Matching accounts">
              {matches.slice(0, 12).map((a) => (
                <li key={a.accountId}>
                  <button
                    type="button"
                    className={cx(styles.result, a.accountId === accountId && styles.selected)}
                    aria-pressed={a.accountId === accountId}
                    onClick={() => {
                      setAccountId(a.accountId);
                      setLast(null);
                    }}
                  >
                    <span className="mono">{a.maskedAccountNumber}</span>
                    <span className="muted small">
                      {ACCOUNT_TYPE_NAMES[a.accountTypeCode] ?? a.accountTypeCode} · {a.currency} ·{' '}
                      {a.branchCode}
                    </span>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </section>

        <form
          className="card stack"
          onSubmit={(e) => void submit(e)}
          aria-labelledby="post-heading"
          noValidate
        >
          <h2 id="post-heading" className="section-title">
            2. Post the transaction
          </h2>
          {selected ? (
            <div className={styles.selectedBox}>
              <span className="mono">{selected.maskedAccountNumber}</span>
              <span className="amount">
                {balance.data
                  ? formatMoney(balance.data.ledgerBalance, balance.data.currency)
                  : '…'}
              </span>
            </div>
          ) : (
            <p className="muted" style={{ margin: 0 }}>
              Choose an account first.
            </p>
          )}
          <div className={styles.kinds} role="radiogroup" aria-label="Transaction type">
            {(['deposit', 'withdrawal'] as const).map((k) => (
              <label key={k} className={styles.kind} data-selected={kind === k}>
                <input
                  type="radio"
                  name="kind"
                  value={k}
                  checked={kind === k}
                  onChange={() => setKind(k)}
                />
                {k === 'deposit' ? 'Deposit' : 'Withdrawal'}
              </label>
            ))}
          </div>
          <div className="field">
            <label htmlFor="cash-amount">Amount{selected ? ` (${selected.currency})` : ''}</label>
            <input
              id="cash-amount"
              inputMode="decimal"
              value={amount}
              onChange={(e) => setAmount(e.target.value.replace(/[^\d.]/g, ''))}
            />
          </div>
          <div className="field">
            <label htmlFor="cash-narrative">Narrative (optional)</label>
            <input
              id="cash-narrative"
              maxLength={140}
              value={narrative}
              onChange={(e) => setNarrative(e.target.value)}
            />
          </div>
          {error && (
            <p className="form-error" role="alert">
              {error}
            </p>
          )}
          {last && (
            <p className={styles.receipt} role="status">
              Posted. New balance: <strong>{formatMoney(last.balanceAfter, last.currency)}</strong>
            </p>
          )}
          <div className="form-actions">
            <button type="submit" className="button" disabled={!valid || posting.isPending}>
              {posting.isPending
                ? 'Posting…'
                : kind === 'deposit'
                  ? 'Post deposit'
                  : 'Post withdrawal'}
            </button>
          </div>
        </form>
      </div>
    </>
  );
}
