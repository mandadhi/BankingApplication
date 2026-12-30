import { useState, type FormEvent } from 'react';
import { Link } from 'react-router';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { ReasonAction } from '@/modules/account-management';
import { formatDate } from '@/shared/lib/formatDate';
import {
  useAddJointHolder,
  useCustomerRelationships,
  useEndRelationship,
} from '../../hooks/useCustomers';
import type { CustomerRelationship } from '../../types/customer';
import { QuerySection } from '../QuerySection/QuerySection';

interface RelationshipsPanelProps {
  readonly customerId: string;
  /** Staff see links to accounts and holders. */
  readonly staff?: boolean;
  readonly canManage?: boolean;
}

/** Who holds the customer's accounts: primary and joint holders, including those who left. */
export function RelationshipsPanel({
  customerId,
  staff = false,
  canManage = false,
}: RelationshipsPanelProps) {
  const relationships = useCustomerRelationships(customerId);

  return (
    <QuerySection heading="Account holders" what="account holders" query={relationships}>
      {(data) => (
        <div className="stack">
          {data.length === 0 ? (
            <p className="muted" style={{ margin: 0 }}>
              No accounts.
            </p>
          ) : (
            <div className="table-wrap">
              <table className="table">
                <caption className="visually-hidden">Holders per account</caption>
                <thead>
                  <tr>
                    <th scope="col">Account</th>
                    <th scope="col">Holder</th>
                    <th scope="col">Role</th>
                    <th scope="col">Since</th>
                    <th scope="col">Until</th>
                    {canManage && (
                      <th scope="col">
                        <span className="visually-hidden">Actions</span>
                      </th>
                    )}
                  </tr>
                </thead>
                <tbody>
                  {data.map((r) => (
                    <RelationshipRow
                      key={r.relationshipId ?? r.accountId}
                      relationship={r}
                      customerId={customerId}
                      staff={staff}
                      canManage={canManage}
                    />
                  ))}
                </tbody>
              </table>
            </div>
          )}
          {canManage && <AddJointHolderForm customerId={customerId} />}
        </div>
      )}
    </QuerySection>
  );
}

interface RowProps extends Required<RelationshipsPanelProps> {
  readonly relationship: CustomerRelationship;
}

function RelationshipRow({ relationship: r, customerId, staff, canManage }: RowProps) {
  const end = useEndRelationship();

  async function remove(reason: string) {
    try {
      await end.mutateAsync({ relationshipId: r.relationshipId!, reason });
      notifications.success(`${r.holderName} is no longer a joint holder.`);
    } catch (e) {
      notifications.error(errorDetail(e, 'The joint holder could not be removed.'));
    }
  }

  return (
    <tr>
      <td className="mono">
        {staff ? (
          <Link to={`/accounts/${r.accountId}`}>{r.maskedAccountNumber}</Link>
        ) : (
          r.maskedAccountNumber
        )}
      </td>
      <td>
        {staff && r.holderCustomerId !== customerId ? (
          <Link to={`/customers/${r.holderCustomerId}`}>{r.holderName}</Link>
        ) : (
          r.holderName
        )}
      </td>
      <td>{r.holderRole === 'Primary' ? 'Primary holder' : 'Joint holder'}</td>
      <td>{r.startedAtUtc ? formatDate(r.startedAtUtc) : 'Opening'}</td>
      <td>
        {r.endedAtUtc && formatDate(r.endedAtUtc)}
        {r.endReason && <div className="muted small">{r.endReason}</div>}
      </td>
      {canManage && (
        <td>
          {r.relationshipId && !r.endedAtUtc && (
            <ReasonAction
              label="Remove"
              confirmLabel="Remove joint holder"
              busy={end.isPending}
              onConfirm={(reason) => void remove(reason)}
            />
          )}
        </td>
      )}
    </tr>
  );
}

function AddJointHolderForm({ customerId }: { readonly customerId: string }) {
  const add = useAddJointHolder(customerId);
  const [accountId, setAccountId] = useState('');
  const [error, setError] = useState<string | null>(null);
  const valid = /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(accountId.trim());

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError(null);
    try {
      await add.mutateAsync(accountId.trim());
      notifications.success('Joint holder added.');
      setAccountId('');
    } catch (e) {
      setError(errorDetail(e, 'The joint holder could not be added.'));
    }
  }

  return (
    <form className="stack" onSubmit={(e) => void submit(e)} noValidate>
      <div className="field">
        <label htmlFor="joint-account">Add this customer to another customer&apos;s account</label>
        <input
          id="joint-account"
          className="mono"
          placeholder="Account ID"
          value={accountId}
          onChange={(e) => setAccountId(e.target.value)}
          aria-describedby="joint-account-hint"
        />
        <span id="joint-account-hint" className="field-hint">
          Copy the ID from the address of the account&apos;s page. The customer has to be active and
          verified.
        </span>
      </div>
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      <div className="form-actions">
        <button
          type="submit"
          className="button button--secondary"
          disabled={!valid || add.isPending}
        >
          {add.isPending ? 'Adding…' : 'Add as joint holder'}
        </button>
      </div>
    </form>
  );
}
