import { useState } from 'react';
import { Link } from 'react-router';
import { errorDetail } from '@/core/http';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { formatDateTime } from '@/shared/lib/formatDateTime';
import { humanize } from '@/shared/lib/humanize';
import { Pager } from '../../components/Pager/Pager';
import { ApplicationStatusBadge } from '../../components/StatusBadges/StatusBadges';
import { useApplications } from '../../hooks/useCustomers';
import type { ApplicationStatus } from '../../types/customer';

const STATUSES: readonly ApplicationStatus[] = [
  'Submitted',
  'UnderReview',
  'InformationRequested',
  'Approved',
  'Rejected',
  'Withdrawn',
];

/** Staff: onboarding applications in the branches they serve. */
export function CustomerApplicationsPage() {
  const [status, setStatus] = useState<ApplicationStatus | ''>('Submitted');
  const [page, setPage] = useState(1);
  const applications = useApplications({ status, page, pageSize: 20 });

  return (
    <>
      <PageHeader
        heading="Customer applications"
        description="People who want to become customers. Check their documents, then decide."
      />
      <div className="field" style={{ maxInlineSize: '16rem', marginBlockEnd: 'var(--space-4)' }}>
        <label htmlFor="application-status">Status</label>
        <select
          id="application-status"
          value={status}
          onChange={(e) => {
            setStatus(e.target.value as ApplicationStatus | '');
            setPage(1);
          }}
        >
          <option value="">All</option>
          {STATUSES.map((s) => (
            <option key={s} value={s}>
              {humanize(s)}
            </option>
          ))}
        </select>
      </div>
      {applications.isPending ? (
        <StateMessage state="loading" message="Loading applications…" />
      ) : applications.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(applications.error, 'Applications could not be loaded.')}
          onRetry={() => void applications.refetch()}
        />
      ) : applications.data.items.length === 0 ? (
        <StateMessage state="empty" message="No applications with this status." />
      ) : (
        <>
          <div className="table-wrap">
            <table className="table">
              <caption className="visually-hidden">Customer applications</caption>
              <thead>
                <tr>
                  <th scope="col">Applicant</th>
                  <th scope="col">Number</th>
                  <th scope="col">Branch</th>
                  <th scope="col">Channel</th>
                  <th scope="col">Submitted</th>
                  <th scope="col">Status</th>
                </tr>
              </thead>
              <tbody>
                {applications.data.items.map((a) => (
                  <tr key={a.applicationId}>
                    <td>
                      <Link to={a.applicationId}>{a.customerName}</Link>
                    </td>
                    <td className="mono">{a.customerNumber}</td>
                    <td>{a.branchCode}</td>
                    <td>{a.channel}</td>
                    <td>{formatDateTime(a.submittedAtUtc)}</td>
                    <td>
                      <ApplicationStatusBadge status={a.status} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Pager page={page} totalPages={applications.data.totalPages} onChange={setPage} />
        </>
      )}
    </>
  );
}
