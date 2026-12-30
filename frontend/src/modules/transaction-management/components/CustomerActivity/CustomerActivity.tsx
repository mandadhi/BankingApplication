import { useState } from 'react';
import { Link } from 'react-router';
import { usePermissions } from '@/core/auth';
import { TransactionPermissions as P } from '../../types/transaction';
import { MoneyFlow } from '../MoneyFlow/MoneyFlow';

/** Staff: one customer's transactions. Nothing is requested from the API until the employee opens them. */
export function CustomerActivity({ customerId }: { readonly customerId: string }) {
  const permissions = usePermissions();
  const [open, setOpen] = useState(false);

  if (!permissions.has(P.read)) {
    return null;
  }
  return (
    <section className="card stack" aria-labelledby="activity-heading">
      <div className="spread">
        <h2 id="activity-heading" className="section-title" style={{ margin: 0 }}>
          Transactions
        </h2>
        <div className="row">
          {permissions.has(P.readLimits) && <Link to="/transactions/limits">Limits</Link>}
          <button
            type="button"
            className="button button--secondary"
            aria-expanded={open}
            onClick={() => setOpen((value) => !value)}
          >
            {open ? 'Hide transactions' : 'Show transactions'}
          </button>
        </div>
      </div>
      {open ? (
        <MoneyFlow customerId={customerId} perspective="customer" />
      ) : (
        <p className="muted" style={{ margin: 0 }}>
          Loaded only when you open them.
        </p>
      )}
    </section>
  );
}
