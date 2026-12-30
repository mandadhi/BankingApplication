import { Link, Navigate, useNavigate } from 'react-router';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { MailingAddressForm } from '../../components/MailingAddress/MailingAddressForm';
import { ProfileForm } from '../../components/ProfileForm/ProfileForm';
import { useMyProfile } from '../../hooks/useCustomers';

/** Customer: change contact details and the mailing address. */
export function EditMyProfilePage() {
  const profile = useMyProfile();
  const navigate = useNavigate();

  if (profile.isPending) {
    return <StateMessage state="loading" message="Loading your profile…" />;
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
  if (!profile.data) {
    return <Navigate to="/customers/profile" replace />;
  }

  return (
    <>
      <PageHeader
        heading="Edit my details"
        actions={
          <Link className="button button--secondary" to="/customers/profile">
            Back to my profile
          </Link>
        }
      />
      <div className="stack">
        <section className="card">
          <ProfileForm
            profile={profile.data}
            onSaved={() => {
              notifications.success('Your details were saved.');
              void navigate('/customers/profile');
            }}
          />
        </section>
        <MailingAddressForm profile={profile.data} />
      </div>
    </>
  );
}
