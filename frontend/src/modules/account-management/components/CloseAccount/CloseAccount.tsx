import { useId, useState } from 'react';
import { Link } from 'react-router';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { Dialog } from '@/shared/components/Dialog/Dialog';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { formatDateTime } from '@/shared/lib/formatDateTime';
import { formatMoney } from '@/shared/lib/formatMoney';
import { useAccountBalance, useAccountClosure } from '../../hooks/useAccounts';
import { ACCOUNT_TYPE_NAMES, type AccountDetails } from '../../types/account';
import styles from './CloseAccount.module.css';

interface AccountProps {
  readonly account: AccountDetails;
}

/** Customer: a quiet way to close this one account. Asks for confirmation; a branch manager then decides. */
export function CloseAccount({ account }: AccountProps) {
  const [open, setOpen] = useState(false);
  if (account.status !== 'Active' || account.closureRequest?.status === 'Pending') {
    return null;
  }
  return (
    <details className={styles.more}>
      <summary>More options</summary>
      <button type="button" className="button button--tertiary" onClick={() => setOpen(true)}>
        Close this account
      </button>
      {open && <ConfirmClosure account={account} onClose={() => setOpen(false)} />}
    </details>
  );
}

function ConfirmClosure({ account, onClose }: AccountProps & { readonly onClose: () => void }) {
  const balance = useAccountBalance(account.accountId);
  const closure = useAccountClosure(account.accountId);
  const [reason, setReason] = useState('');
  const [error, setError] = useState<string | null>(null);
  const reasonId = useId();
  const name = ACCOUNT_TYPE_NAMES[account.accountTypeCode] ?? account.accountTypeCode;

  async function send() {
    setError(null);
    try {
      await closure.mutateAsync({ step: 'request', reason: reason.trim() });
      notifications.success('Request sent. We will notify you when your branch has decided.');
      onClose();
    } catch (e) {
      setError(errorDetail(e, 'The request could not be sent.'));
    }
  }

  const keep = (
    <button type="button" className="button" disabled={closure.isPending} onClick={onClose}>
      Keep my account
    </button>
  );

  return (
    <Dialog title="Close this account?" onClose={onClose}>
      <p className={styles.account}>
        <strong>{name}</strong> <span className="mono">{account.accountNumber}</span>
      </p>
      {balance.isPending ? (
        <StateMessage state="loading" message="Checking the balance…" />
      ) : balance.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(balance.error, 'The balance could not be checked.')}
          onRetry={() => void balance.refetch()}
        />
      ) : balance.data.ledgerBalance !== 0 ? (
        <>
          <p>
            There is still {formatMoney(balance.data.ledgerBalance, balance.data.currency)} in this
            account. Move it first, then you can close the account.
          </p>
          <div className="form-actions">
            <Link className="button button--secondary" to={`/money/send?from=${account.accountId}`}>
              Send money
            </Link>
            {keep}
          </div>
        </>
      ) : (
        <>
          <p>
            Closing is permanent. Your branch reviews the request, and you can use the account until
            then. Your statements are kept.
          </p>
          <div className="field">
            <label htmlFor={reasonId}>Why are you closing it?</label>
            <textarea
              id={reasonId}
              rows={2}
              maxLength={500}
              value={reason}
              onChange={(e) => setReason(e.target.value)}
            />
          </div>
          {error && (
            <p className="form-error" role="alert">
              {error}
            </p>
          )}
          <div className="form-actions">
            <button
              type="button"
              className="button button--danger"
              disabled={!reason.trim() || closure.isPending}
              onClick={() => void send()}
            >
              {closure.isPending ? 'Sending request…' : 'Yes, close it'}
            </button>
            {keep}
          </div>
        </>
      )}
      {(balance.isPending || balance.isError) && <div className="form-actions">{keep}</div>}
    </Dialog>
  );
}

/** Customer: a closure request that is waiting, or why the last one was declined. */
export function ClosureStatus({ account }: AccountProps) {
  const closure = useAccountClosure(account.accountId);
  const request = account.closureRequest;
  if (account.status === 'Closed') {
    return (
      <p className={styles.notice} role="status">
        This account is closed. You can still see its statement.
      </p>
    );
  }
  if (account.status !== 'Active' || !request) {
    return null;
  }

  async function withdraw() {
    try {
      await closure.mutateAsync({ step: 'withdraw' });
      notifications.success('Your account stays open.');
    } catch (e) {
      notifications.error(errorDetail(e, 'The request could not be withdrawn.'));
    }
  }

  if (request.status === 'Pending') {
    return (
      <div className={`${styles.notice} spread`} role="status">
        <span>
          You asked to close this account on {formatDateTime(request.requestedAtUtc)}. Your branch
          is reviewing it.
        </span>
        <button
          type="button"
          className="button button--small"
          disabled={closure.isPending}
          onClick={() => void withdraw()}
        >
          Keep my account
        </button>
      </div>
    );
  }
  return request.status === 'Declined' ? (
    <p className={styles.notice} role="status">
      Your branch did not close this account: “{request.decisionReason}”
    </p>
  ) : null;
}
