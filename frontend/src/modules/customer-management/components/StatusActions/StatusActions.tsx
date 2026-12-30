import { useState } from 'react';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { ReasonAction } from '@/modules/account-management';
import { useChangeStatus } from '../../hooks/useCustomers';
import type { CustomerProfile, CustomerStatus } from '../../types/customer';

/** Managers: suspend, reinstate or close a customer. */
export function StatusActions({ customer }: { readonly customer: CustomerProfile }) {
  const change = useChangeStatus(customer.customerId);
  const [error, setError] = useState<string | null>(null);

  async function move(status: CustomerStatus, reason: string) {
    setError(null);
    try {
      await change.mutateAsync({ status, reason });
      notifications.success('The status was changed.');
    } catch (e) {
      setError(errorDetail(e, 'The status could not be changed.'));
    }
  }

  if (customer.status === 'Closed') {
    return null;
  }
  return (
    <section className="card stack" aria-labelledby="status-heading">
      <h2 id="status-heading" className="section-title">
        Customer status
      </h2>
      <p className="muted small" style={{ margin: 0 }}>
        A suspended customer cannot open new accounts. Existing accounts keep working unless you
        freeze them. Closing is final and needs all accounts closed first.
      </p>
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      {/* The key closes an open reason form once the status has changed. */}
      <div key={customer.status} className="row">
        {customer.status === 'Active' && (
          <ReasonAction
            label="Suspend"
            confirmLabel="Suspend customer"
            tone="secondary"
            busy={change.isPending}
            onConfirm={(reason) => void move('Suspended', reason)}
          />
        )}
        {customer.status === 'Suspended' && (
          <ReasonAction
            label="Reinstate"
            confirmLabel="Reinstate customer"
            tone="secondary"
            busy={change.isPending}
            onConfirm={(reason) => void move('Active', reason)}
          />
        )}
        <ReasonAction
          label="Close customer"
          confirmLabel="Close customer for good"
          busy={change.isPending}
          onConfirm={(reason) => void move('Closed', reason)}
        />
      </div>
    </section>
  );
}
