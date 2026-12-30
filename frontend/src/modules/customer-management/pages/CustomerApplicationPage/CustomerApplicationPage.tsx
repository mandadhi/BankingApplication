import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { usePermissions } from '@/core/auth';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { ReasonAction } from '@/modules/account-management';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { formatDateTime } from '@/shared/lib/formatDateTime';
import { CustomerProfileCard } from '../../components/CustomerProfileCard/CustomerProfileCard';
import { KycPanel } from '../../components/KycPanel/KycPanel';
import { ApplicationHistory } from '../../components/OnboardingPanel/ApplicationHistory';
import { ApplicationStatusBadge } from '../../components/StatusBadges/StatusBadges';
import { useApplication, useCustomer, useMoveApplication } from '../../hooks/useCustomers';
import {
  CustomerPermissions as P,
  type ApplicationStep,
  type CustomerApplication,
} from '../../types/customer';

const DONE: Partial<Record<ApplicationStep, string>> = {
  'start-review': 'You are now reviewing this application.',
  'request-information': 'The applicant was asked for more information.',
  approve: 'Application approved. The customer is active.',
  reject: 'Application rejected.',
  resubmit: 'The application is back in the queue.',
  withdraw: 'The application was withdrawn.',
};

/** Staff: one application with the applicant's details and documents. Managers decide here. */
export function CustomerApplicationPage() {
  const { applicationId } = useParams();
  const application = useApplication(applicationId);
  const customer = useCustomer(application.data?.customerId);
  const permissions = usePermissions();

  const back = (
    <Link className="button button--secondary" to="/customers/applications">
      Back to applications
    </Link>
  );

  if (application.isPending) {
    return <StateMessage state="loading" message="Loading application…" />;
  }
  if (application.isError) {
    return (
      <>
        <PageHeader heading="Application" actions={back} />
        <StateMessage
          state="error"
          message={errorDetail(application.error, 'The application could not be loaded.')}
          onRetry={() => void application.refetch()}
        />
      </>
    );
  }

  const a = application.data;
  return (
    <>
      <PageHeader
        heading={`Application · ${a.customerName}`}
        description={`Submitted ${formatDateTime(a.submittedAtUtc)}${a.submittedBy ? ` by ${a.submittedBy}` : ''} · branch ${a.branchCode}`}
        actions={back}
      />
      <div className="stack">
        {customer.data && (
          <CustomerProfileCard
            profile={customer.data}
            actions={<Link to={`/customers/${a.customerId}`}>Open the customer&apos;s page</Link>}
          />
        )}
        {customer.isError && (
          <StateMessage
            state="error"
            message={errorDetail(customer.error, 'The applicant could not be loaded.')}
            onRetry={() => void customer.refetch()}
          />
        )}
        <KycPanel
          customerId={a.customerId}
          canUpload={permissions.has(P.register) && !a.decidedAtUtc}
          canOpen={permissions.has(P.reviewKyc)}
          canReview={permissions.has(P.reviewKyc)}
        />
        <section className="card stack" aria-labelledby="decision-heading">
          <div className="spread">
            <h2 id="decision-heading" className="section-title" style={{ margin: 0 }}>
              Decision
            </h2>
            <ApplicationStatusBadge status={a.status} />
          </div>
          <Decision
            key={a.status}
            application={a}
            verified={customer.data?.kycStatus === 'Verified'}
            canReview={permissions.has(P.reviewApplications)}
            canContribute={permissions.has(P.register)}
          />
          <ApplicationHistory history={a.history} />
        </section>
      </div>
    </>
  );
}

interface DecisionProps {
  readonly application: CustomerApplication;
  readonly verified: boolean;
  readonly canReview: boolean;
  readonly canContribute: boolean;
}

function Decision({ application, verified, canReview, canContribute }: DecisionProps) {
  const move = useMoveApplication();
  const [error, setError] = useState<string | null>(null);
  const { applicationId, status } = application;

  async function act(step: ApplicationStep, text?: string) {
    setError(null);
    try {
      await move.mutateAsync({ applicationId, step, text });
      notifications.success(DONE[step] ?? 'Saved.');
    } catch (e) {
      setError(errorDetail(e, 'This could not be saved.'));
    }
  }

  return (
    <>
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      {canReview && status === 'Submitted' && (
        <div>
          <button
            type="button"
            className="button"
            disabled={move.isPending}
            onClick={() => void act('start-review')}
          >
            Start review
          </button>
        </div>
      )}
      {canReview && status === 'UnderReview' && (
        <>
          {!verified && (
            <p className="muted" style={{ margin: 0 }}>
              Verify one proof of identity and one proof of address above before you approve.
            </p>
          )}
          <div className="row">
            <button
              type="button"
              className="button button--success"
              disabled={!verified || move.isPending}
              onClick={() => void act('approve')}
            >
              Approve
            </button>
            <ReasonAction
              label="Ask for information"
              confirmLabel="Send request"
              tone="secondary"
              busy={move.isPending}
              onConfirm={(note) => void act('request-information', note)}
            />
            <ReasonAction
              label="Reject"
              confirmLabel="Reject application"
              busy={move.isPending}
              onConfirm={(reason) => void act('reject', reason)}
            />
          </div>
        </>
      )}
      {canContribute && status === 'InformationRequested' && (
        <div>
          <button
            type="button"
            className="button button--secondary"
            disabled={move.isPending}
            onClick={() => void act('resubmit')}
          >
            Information received, send back for review
          </button>
        </div>
      )}
    </>
  );
}
