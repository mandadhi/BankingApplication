import { useMemo, useState, type FormEvent, type ReactNode } from 'react';
import { Link } from 'react-router';
import { errorDetail, isDefiniteRefusal } from '@/core/http';
import {
  ACCOUNT_TYPE_NAMES,
  useAccountBalance,
  useAccounts,
  type AccountSummary,
} from '@/modules/account-management';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { ResultPanel } from '@/shared/components/ResultPanel/ResultPanel';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { formatMoney } from '@/shared/lib/formatMoney';
import { usePostMoney, useTransactionLimits } from '../../hooks/useTransactions';
import { SendMoneyTabs } from '../Tabs/Tabs';
import { parseAmount, TYPE_LABELS } from '../../lib/transactions';
import type { MoneyOperation, Transaction, TransactionLimit } from '../../types/transaction';

const ACTIVE_ACCOUNTS = { status: 'Active', branchCode: null, page: 1, pageSize: 100 } as const;

const TEXT: Record<
  MoneyOperation,
  { heading: string; description: string; confirm: string; limit: TransactionLimit['type'] }
> = {
  deposit: {
    heading: 'New deposit',
    description: 'Pay cash into a customer’s account.',
    confirm: 'Confirm deposit',
    limit: 'Deposit',
  },
  withdraw: {
    heading: 'New withdrawal',
    description: 'Pay cash out of a customer’s account.',
    confirm: 'Confirm withdrawal',
    limit: 'Withdrawal',
  },
  transfer: {
    heading: 'Send money',
    description: 'Between your own accounts in the same currency.',
    confirm: 'Confirm transfer',
    limit: 'Transfer',
  },
};

const accountText = (a: AccountSummary) =>
  `${a.maskedAccountNumber} · ${ACCOUNT_TYPE_NAMES[a.accountTypeCode] ?? a.accountTypeCode} · ${a.currency}`;

/** Enter, review, confirm, receipt: the same steps for deposits, withdrawals and transfers. */
export function TransactionForm({ operation }: { readonly operation: MoneyOperation }) {
  const text = TEXT[operation];
  const accounts = useAccounts(ACTIVE_ACCOUNTS);
  const limits = useTransactionLimits();
  const posting = usePostMoney(operation);
  const [search, setSearch] = useState('');
  const [accountId, setAccountId] = useState('');
  const [destinationId, setDestinationId] = useState('');
  const [amountText, setAmountText] = useState('');
  const [description, setDescription] = useState('');
  const [touched, setTouched] = useState(false);
  /** One key per confirmation. Set while reviewing; kept when the outcome of a request is unknown. */
  const [key, setKey] = useState<string | null>(null);
  /** What went wrong. Without a key it was refused; with one the answer was lost and it can be repeated safely. */
  const [failure, setFailure] = useState<string | null>(null);
  const [receipt, setReceipt] = useState<Transaction | null>(null);

  const items = useMemo(() => accounts.data?.items ?? [], [accounts.data]);
  const account = items.find((a) => a.accountId === accountId);
  const destination = items.find((a) => a.accountId === destinationId);
  const matches = items.filter(
    (a) => a === account || a.maskedAccountNumber.endsWith(search.trim()),
  );
  const destinations = items.filter(
    (a) => a.accountId !== accountId && a.currency === account?.currency,
  );
  const balance = useAccountBalance(account?.accountId);
  const limit = limits.data?.find((l) => l.type === text.limit && l.currency === account?.currency);
  const amount = parseAmount(amountText);

  const amountError = !amount
    ? 'Enter an amount above zero, with at most two decimals.'
    : limit && amount > limit.perTransaction
      ? `The limit for one transaction is ${formatMoney(limit.perTransaction, limit.currency)}.`
      : operation !== 'deposit' && balance.data && amount > balance.data.ledgerBalance
        ? 'There is not enough money in the account.'
        : null;
  const valid = account && !amountError && (operation !== 'transfer' || destination);

  function review(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setTouched(true);
    if (valid) {
      setKey(crypto.randomUUID());
    }
  }

  function startOver() {
    setKey(null);
    setReceipt(null);
    setAmountText('');
    setDescription('');
    setTouched(false);
    setFailure(null);
  }

  async function confirm() {
    if (!account || !amount || !key) {
      return;
    }
    setFailure(null);
    try {
      const shared = {
        amount,
        currency: account.currency,
        description: description.trim() || null,
      };
      const result = await posting.mutateAsync({
        key,
        request:
          operation === 'transfer'
            ? { sourceAccountId: accountId, destinationAccountId: destinationId, ...shared }
            : { accountId, ...shared },
      });
      setReceipt(result);
      setKey(null);
    } catch (e) {
      if (isDefiniteRefusal(e)) {
        setFailure(errorDetail(e, 'The transaction was refused.'));
        setKey(null);
      } else {
        setFailure(
          `${errorDetail(e, 'We did not get an answer from the bank.')} You can safely try again: the money will not be moved twice.`,
        );
      }
    }
  }

  let body: ReactNode;
  if (accounts.isPending) {
    body = <StateMessage state="loading" message="Loading accounts…" />;
  } else if (accounts.isError) {
    body = (
      <StateMessage
        state="error"
        message={errorDetail(accounts.error, 'Accounts could not be loaded.')}
        onRetry={() => void accounts.refetch()}
      />
    );
  } else if (posting.isPending) {
    body = (
      <ResultPanel
        state="processing"
        title="Moving the money…"
        amount={account && amount ? formatMoney(amount, account.currency) : undefined}
      />
    );
  } else if (failure) {
    body = (
      <ResultPanel
        state="failure"
        title={key ? 'We could not confirm the transaction' : 'Transaction refused'}
        actions={
          key ? (
            <button type="button" className="button" onClick={() => void confirm()}>
              Try again
            </button>
          ) : (
            <button type="button" className="button" onClick={() => setFailure(null)}>
              Change details
            </button>
          )
        }
      >
        <p>{failure}</p>
        {!key && <p className="muted">No money was moved.</p>}
      </ResultPanel>
    );
  } else if (receipt) {
    body = (
      <ResultPanel
        state="success"
        title={`${TYPE_LABELS[receipt.type]} completed`}
        amount={formatMoney(receipt.amount, receipt.currency)}
        actions={
          <button type="button" className="button" onClick={startOver}>
            Make another
          </button>
        }
      >
        <p>
          Reference{' '}
          <Link className="mono" to={`/transactions/${receipt.transactionId}`}>
            {receipt.reference}
          </Link>
        </p>
      </ResultPanel>
    );
  } else if (items.length === 0) {
    body = <StateMessage state="empty" message="There are no active accounts to use." />;
  } else if (key && account && amount) {
    body = (
      <section className="card stack" aria-labelledby="review-heading">
        <h2 id="review-heading" className="section-title">
          Check the details
        </h2>
        <dl className="form-grid" style={{ margin: 0 }}>
          <Detail label={operation === 'transfer' ? 'From' : 'Account'}>
            {accountText(account)}
          </Detail>
          {operation === 'transfer' && destination && (
            <Detail label="To">{accountText(destination)}</Detail>
          )}
          <Detail label="Amount">{formatMoney(amount, account.currency)}</Detail>
          {description.trim() && <Detail label="Description">{description.trim()}</Detail>}
        </dl>
        <div className="form-actions">
          <button type="button" className="button button--secondary" onClick={() => setKey(null)}>
            Change
          </button>
          <button type="button" className="button" onClick={() => void confirm()}>
            {text.confirm}
          </button>
        </div>
      </section>
    );
  } else {
    body = (
      <form className="card stack" onSubmit={review} noValidate>
        <div className="form-grid">
          {operation !== 'transfer' && (
            <div className="field field--full">
              <label htmlFor="tx-search">Find by the last digits of the account</label>
              <input
                id="tx-search"
                type="search"
                inputMode="numeric"
                value={search}
                onChange={(e) => setSearch(e.target.value.replace(/\D/g, ''))}
              />
            </div>
          )}
          <div className="field">
            <label htmlFor="tx-account">{operation === 'transfer' ? 'From' : 'Account'}</label>
            <select
              id="tx-account"
              value={accountId}
              aria-invalid={touched && !account}
              onChange={(e) => {
                setAccountId(e.target.value);
                setDestinationId('');
              }}
            >
              <option value="">Choose an account</option>
              {matches.map((a) => (
                <option key={a.accountId} value={a.accountId}>
                  {accountText(a)}
                </option>
              ))}
            </select>
            {balance.data && (
              <span className="field-hint">
                Balance: {formatMoney(balance.data.ledgerBalance, balance.data.currency)}
              </span>
            )}
          </div>
          {operation === 'transfer' && (
            <div className="field">
              <label htmlFor="tx-destination">To</label>
              <select
                id="tx-destination"
                value={destinationId}
                disabled={!account}
                aria-invalid={touched && !destination}
                onChange={(e) => setDestinationId(e.target.value)}
              >
                <option value="">Choose an account</option>
                {destinations.map((a) => (
                  <option key={a.accountId} value={a.accountId}>
                    {accountText(a)}
                  </option>
                ))}
              </select>
              {account && destinations.length === 0 && (
                <span className="field-hint">You have no other {account.currency} account.</span>
              )}
            </div>
          )}
          <div className="field">
            <label htmlFor="tx-amount">Amount{account ? ` (${account.currency})` : ''}</label>
            <input
              id="tx-amount"
              inputMode="decimal"
              autoComplete="off"
              value={amountText}
              aria-invalid={touched && amountError !== null}
              aria-describedby="tx-amount-hint"
              onChange={(e) => setAmountText(e.target.value.replace(/[^\d.]/g, ''))}
            />
            <span id="tx-amount-hint" className="field-hint">
              {limit &&
                `Up to ${formatMoney(limit.perTransaction, limit.currency)} at a time, ${formatMoney(limit.daily, limit.currency)} a day.`}
            </span>
          </div>
          <div className="field">
            <label htmlFor="tx-description">Description (optional)</label>
            <input
              id="tx-description"
              maxLength={140}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
            />
          </div>
        </div>
        {touched && !valid && (
          <p className="form-error" role="alert">
            {account && (operation !== 'transfer' || destination)
              ? amountError
              : 'Choose the account.'}
          </p>
        )}
        <div className="form-actions">
          <button type="submit" className="button">
            Continue
          </button>
        </div>
      </form>
    );
  }

  return (
    <>
      <PageHeader heading={text.heading} description={text.description} />
      {operation === 'transfer' && <SendMoneyTabs />}
      {body}
    </>
  );
}

function Detail({ label, children }: { readonly label: string; readonly children: ReactNode }) {
  return (
    <div>
      <dt className="muted small">{label}</dt>
      <dd style={{ margin: 0 }}>{children}</dd>
    </div>
  );
}
