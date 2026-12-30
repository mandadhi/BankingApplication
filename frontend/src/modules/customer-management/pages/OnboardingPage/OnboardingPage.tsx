import { useState } from 'react';
import { Link } from 'react-router';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { KycPanel } from '../../components/KycPanel/KycPanel';
import { ApplicationHistory } from '../../components/OnboardingPanel/ApplicationHistory';
import { SubmitApplicationForm } from '../../components/OnboardingPanel/SubmitApplicationForm';
import { QuerySection } from '../../components/QuerySection/QuerySection';
import { ApplicationStatusBadge } from '../../components/StatusBadges/StatusBadges';
import {
  useApplication,
  useApplications,
  useMoveApplication,
  useMyProfile,
} from '../../hooks/useCustomers';
import {
  OPEN_APPLICATION,
  type ApplicationStatus,
  type CustomerApplication,
  type CustomerProfile,
} from '../../types/customer';

const EXPLANATION: Record<ApplicationStatus, string> = {
  Submitted: 'Your application is waiting for an employee to review it.',
  UnderReview: 'An employee is reviewing your application and documents.',
  InformationRequested: 'We need something more from you before we can decide.',
  Approved: 'Your application was approved.',
  Rejected: 'Your application was not approved. You can apply again.',
  Withdrawn: 'You withdrew this application. You can apply again.',
};

/** Customer: upload documents, apply to become a customer and follow the review. */
export function OnboardingPage() {
  const profile = useMyProfile();

  if (profile.isPending) {
    return <StateMessage state="loading" message="Loading…" />;
  }
  if (profile.isError) {
    return (
      <StateMessage
        state="error"
        message={errorDetail(profile.error, 'Your profile could not be loaded.')}
        onRetry={() => void profile.refetch()}
      />
    );
  }

  return (
    <>
      <PageHeader
        heading="Documents and verification"
        description="We need one proof of identity and one proof of address to verify who you are."
      />
      {profile.data ? (
        <div className="stack">
          <KycPanel
            customerId={profile.data.customerId}
            canUpload={profile.data.status !== 'Closed'}
            canOpen
            canReview={false}
          />
          <MyApplication profile={profile.data} />
        </div>
      ) : (
        <section className="card stack">
          <p style={{ margin: 0 }}>Fill in your personal details first.</p>
          <div>
            <Link className="button" to="/customers/profile">
              Go to my profile
            </Link>
          </div>
        </section>
      )}
    </>
  );
}

function MyApplication({ profile }: { readonly profile: CustomerProfile }) {
  const applications = useApplications({ status: '', page: 1, pageSize: 1 });

  return (
    <QuerySection heading="Application" what="your application" query={applications}>
      {(data) => {
        const latest = data.items.at(0);
        const mayApply =
          profile.status === 'Prospect' && !(latest && OPEN_APPLICATION.includes(latest.status));
        return (
          <div className="stack">
            {latest && <ApplicationProgress key={latest.applicationId} application={latest} />}
            {mayApply && (
              <>
                <p className="muted" style={{ margin: 0 }}>
                  Once both documents are uploaded, choose the branch that should review your
                  application.
                </p>
                <SubmitApplicationForm customerId={null} />
              </>
            )}
            {!latest && !mayApply && (
              <p className="muted" style={{ margin: 0 }}>
                You are already a customer, so there is nothing to apply for.
              </p>
            )}
          </div>
        );
      }}
    </QuerySection>
  );
}

function ApplicationProgress({ application }: { readonly application: CustomerApplication }) {
  const details = useApplication(application.applicationId);
  const move = useMoveApplication();
  const [answer, setAnswer] = useState('');
  const [error, setError] = useState<string | null>(null);
  const { applicationId, status, note } = application;

  async function act(step: 'resubmit' | 'withdraw') {
    setError(null);
    try {
      await move.mutateAsync({ applicationId, step, text: answer.trim() });
      notifications.success(
        step === 'resubmit' ? 'Your answer was sent.' : 'Your application was withdrawn.',
      );
    } catch (e) {
      setError(errorDetail(e, 'This did not work. Try again.'));
    }
  }

  return (
    <div className="stack">
      <div className="spread">
        <span>{EXPLANATION[status]}</span>
        <ApplicationStatusBadge status={status} />
      </div>
      {note && (status === 'InformationRequested' || status === 'Rejected') && (
        <p style={{ margin: 0 }}>
          <strong>Message from the bank:</strong> {note}
        </p>
      )}
      {status === 'InformationRequested' && (
        <div className="field">
          <label htmlFor="application-answer">Your answer (optional)</label>
          <textarea
            id="application-answer"
            rows={3}
            maxLength={500}
            value={answer}
            onChange={(e) => setAnswer(e.target.value)}
          />
          <span className="field-hint">
            If we asked for a document, upload it above before you send your answer.
          </span>
        </div>
      )}
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      {OPEN_APPLICATION.includes(status) && (
        <div className="row">
          {status === 'InformationRequested' && (
            <button
              type="button"
              className="button"
              disabled={move.isPending}
              onClick={() => void act('resubmit')}
            >
              Send back for review
            </button>
          )}
          <button
            type="button"
            className="button button--danger"
            disabled={move.isPending}
            onClick={() => void act('withdraw')}
          >
            Withdraw application
          </button>
        </div>
      )}
      {details.data && (
        <details>
          <summary>Application history</summary>
          <ApplicationHistory history={details.data.history} />
        </details>
      )}
    </div>
  );
}
