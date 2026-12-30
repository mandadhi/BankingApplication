import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import { usePermissions } from '@/core/auth';
import { errorDetail } from '@/core/http';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { formatDate } from '@/shared/lib/formatDate';
import { Pager } from '../../components/Pager/Pager';
import { CustomerStatusBadge, KycBadge } from '../../components/StatusBadges/StatusBadges';
import { useCustomers } from '../../hooks/useCustomers';
import {
  CustomerPermissions,
  type CustomerListFilter,
  type CustomerSort,
  type CustomerStatus,
  type KycStatus,
} from '../../types/customer';

const START: CustomerListFilter = {
  search: '',
  status: '',
  kycStatus: '',
  registeredFrom: '',
  registeredTo: '',
  sort: 'Name',
  descending: false,
  page: 1,
  pageSize: 20,
};

const ORDERS: readonly [string, CustomerSort, boolean][] = [
  ['Name', 'Name', false],
  ['Newest first', 'Registered', true],
  ['Oldest first', 'Registered', false],
  ['Customer number', 'Number', false],
];

/** Staff: find customers by name, email, phone or number, and filter them. */
export function CustomersDirectoryPage() {
  const permissions = usePermissions();
  const [input, setInput] = useState('');
  const [filter, setFilter] = useState(START);
  const customers = useCustomers(filter);

  // Any change to the filter starts again at page 1.
  const change = (changes: Partial<CustomerListFilter>) =>
    setFilter((f) => ({ ...f, page: 1, ...changes }));

  useEffect(() => {
    const timer = setTimeout(() => change({ search: input.trim() }), 300);
    return () => clearTimeout(timer);
  }, [input]);

  return (
    <>
      <PageHeader
        heading="Customers"
        description="Customers of the bank and their verification status."
        actions={
          permissions.has(CustomerPermissions.register) && (
            <Link className="button" to="new">
              Register a customer
            </Link>
          )
        }
      />
      <div className="form-grid" style={{ marginBlockEnd: 'var(--space-4)' }}>
        <div className="field">
          <label htmlFor="customer-search">Search</label>
          <input
            id="customer-search"
            type="search"
            placeholder="Name, email, phone or customer number"
            value={input}
            onChange={(e) => setInput(e.target.value)}
          />
        </div>
        <div className="field">
          <label htmlFor="customer-status">Status</label>
          <select
            id="customer-status"
            value={filter.status}
            onChange={(e) => change({ status: e.target.value as CustomerStatus | '' })}
          >
            <option value="">Any</option>
            <option value="Prospect">Prospect</option>
            <option value="Active">Active</option>
            <option value="Suspended">Suspended</option>
            <option value="Closed">Closed</option>
          </select>
        </div>
        <div className="field">
          <label htmlFor="customer-kyc">Verification</label>
          <select
            id="customer-kyc"
            value={filter.kycStatus}
            onChange={(e) => change({ kycStatus: e.target.value as KycStatus | '' })}
          >
            <option value="">Any</option>
            <option value="Pending">Pending</option>
            <option value="Verified">Verified</option>
            <option value="Rejected">Failed</option>
            <option value="Expired">Expired</option>
          </select>
        </div>
        <div className="field">
          <label htmlFor="customer-from">Registered from</label>
          <input
            id="customer-from"
            type="date"
            value={filter.registeredFrom}
            max={filter.registeredTo || undefined}
            onChange={(e) => change({ registeredFrom: e.target.value })}
          />
        </div>
        <div className="field">
          <label htmlFor="customer-to">Registered to</label>
          <input
            id="customer-to"
            type="date"
            value={filter.registeredTo}
            min={filter.registeredFrom || undefined}
            onChange={(e) => change({ registeredTo: e.target.value })}
          />
        </div>
        <div className="field">
          <label htmlFor="customer-order">Order by</label>
          <select
            id="customer-order"
            value={ORDERS.findIndex(
              ([, sort, descending]) => sort === filter.sort && descending === filter.descending,
            )}
            onChange={(e) => {
              const [, sort, descending] = ORDERS[Number(e.target.value)];
              change({ sort, descending });
            }}
          >
            {ORDERS.map(([label], index) => (
              <option key={label} value={index}>
                {label}
              </option>
            ))}
          </select>
        </div>
      </div>
      {customers.isPending ? (
        <StateMessage state="loading" message="Loading customers…" />
      ) : customers.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(customers.error, 'Customers could not be loaded.')}
          onRetry={() => void customers.refetch()}
        />
      ) : customers.data.items.length === 0 ? (
        <StateMessage state="empty" message="No customers match your search." />
      ) : (
        <>
          <div className="table-wrap">
            <table className="table">
              <caption className="visually-hidden">Customers</caption>
              <thead>
                <tr>
                  <th scope="col">Number</th>
                  <th scope="col">Name</th>
                  <th scope="col">Email</th>
                  <th scope="col">Phone</th>
                  <th scope="col">Status</th>
                  <th scope="col">Verification</th>
                  <th scope="col">Registered</th>
                </tr>
              </thead>
              <tbody>
                {customers.data.items.map((c) => (
                  <tr key={c.customerId}>
                    <td className="mono">{c.customerNumber}</td>
                    <td>
                      <Link to={c.customerId}>{c.fullName}</Link>
                    </td>
                    <td>{c.email}</td>
                    <td>{c.phone}</td>
                    <td>
                      <CustomerStatusBadge status={c.status} />
                    </td>
                    <td>
                      <KycBadge status={c.kycStatus} />
                    </td>
                    <td>{formatDate(c.createdAtUtc)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Pager
            page={filter.page}
            totalPages={customers.data.totalPages}
            onChange={(page) => change({ page })}
          />
        </>
      )}
    </>
  );
}
