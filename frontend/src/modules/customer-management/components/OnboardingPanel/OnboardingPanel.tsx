import { Link } from 'react-router';
import { useCurrentUser } from '@/core/auth';
import { formatDate } from '@/shared/lib/formatDate';
import { useApplications } from '../../hooks/useCustomers';
import { OPEN_APPLICATION, type CustomerProfile } from '../../types/customer';
import { QuerySection } from '../QuerySection/QuerySection';
import { ApplicationStatusBadge } from '../StatusBadges/StatusBadges';
import { SubmitApplicationForm } from './SubmitApplicationForm';

interface OnboardingPanelProps {
  readonly customer: CustomerProfile;
  readonly canSubmit: boolean;
}

/** Staff: a customer's onboarding applications, and a form to submit one while they are still a prospect. */
export function OnboardingPanel({ customer, canSubmit }: OnboardingPanelProps) {
  const scope = useCurrentUser().data?.scope;
  const applications = useApplications({
    status: '',
    customerId: customer.customerId,
    page: 1,
    pageSize: 20,
  });

  return (
    <QuerySection heading="Onboarding" what="applications" query={applications}>
      {(data) => (
        <div className="stack">
          {data.items.length === 0 && (
            <p className="muted" style={{ margin: 0 }}>
              No applications.
            </p>
          )}
          {data.items.map((a) => (
            <div key={a.applicationId} className="spread">
              <Link to={`/customers/applications/${a.applicationId}`}>
                Application of {formatDate(a.submittedAtUtc)} · {a.branchCode}
              </Link>
              <ApplicationStatusBadge status={a.status} />
            </div>
          ))}
          {canSubmit &&
            customer.status === 'Prospect' &&
            !data.items.some((a) => OPEN_APPLICATION.includes(a.status)) && (
              <SubmitApplicationForm
                customerId={customer.customerId}
                branchCodes={scope?.isGlobal ? null : (scope?.branchCodes ?? [])}
              />
            )}
        </div>
      )}
    </QuerySection>
  );
}
