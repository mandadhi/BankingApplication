import { useState } from 'react';
import { usePermissions } from '@/core/auth';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { formatDateTime } from '@/shared/lib/formatDateTime';
import { useAccountClosure } from '../../hooks/useAccounts';
import { AccountPermissions, type ClosureRequest } from '../../types/account';
import { ReasonAction } from '../ReasonAction/ReasonAction';

interface ClosureDecisionProps {
  readonly accountId: string;
  readonly request: ClosureRequest;
}

/** Staff: a customer's pending closure request. Managers approve or decline; others see that it is waiting. */
export function ClosureDecision({ accountId, request }: ClosureDecisionProps) {
  const permissions = usePermissions();
  const closure = useAccountClosure(accountId);
  const [confirmed, setConfirmed] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function decide(step: 'approve' | 'decline', reason?: string) {
    setError(null);
    try {
      await closure.mutateAsync({ step, reason });
      notifications.success(step === 'approve' ? 'Account closed.' : 'Closure request declined.');
    } catch (e) {
      setError(errorDetail(e, 'The decision could not be saved.'));
    }
  }

  return (
    <section className="card stack" aria-labelledby="closure-heading">
      <h2 id="closure-heading" className="section-title">
        The customer asked to close this account
      </h2>
      <p style={{ margin: 0 }}>“{request.reason}”</p>
      <p className="muted small" style={{ margin: 0 }}>
        Requested {formatDateTime(request.requestedAtUtc)}
      </p>
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      {permissions.has(AccountPermissions.close) ? (
        <>
          <label className="row">
            <input
              type="checkbox"
              style={{ inlineSize: 'auto' }}
              checked={confirmed}
              onChange={(e) => setConfirmed(e.target.checked)}
            />
            I understand that a closed account cannot be reopened.
          </label>
          <div className="row">
            <button
              type="button"
              className="button button--danger"
              disabled={!confirmed || closure.isPending}
              onClick={() => void decide('approve')}
            >
              Approve and close
            </button>
            <ReasonAction
              label="Decline"
              confirmLabel="Decline request"
              tone="secondary"
              busy={closure.isPending}
              onConfirm={(reason) => void decide('decline', reason)}
            />
          </div>
        </>
      ) : (
        <p className="muted" style={{ margin: 0 }}>
          Waiting for a branch manager to decide.
        </p>
      )}
    </section>
  );
}
