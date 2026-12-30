import { useSessionClaims } from '@/core/auth';
import { useUpdateMyProfile } from '../../hooks/useCustomers';
import type { CustomerProfile } from '../../types/customer';
import { CustomerForm } from '../CustomerForm/CustomerForm';

interface ProfileFormProps {
  /** Current profile, or null for a customer who has not filled it in yet. */
  readonly profile: CustomerProfile | null;
  readonly submitLabel?: string;
  readonly onSaved?: (profile: CustomerProfile) => void;
}

/** The signed-in customer's own details. Used on the profile page and as step 1 of opening an account. */
export function ProfileForm({ profile, submitLabel = 'Save details', onSaved }: ProfileFormProps) {
  const update = useUpdateMyProfile();
  // A new customer's sign-in already holds their name and email: start from those.
  const claims = useSessionClaims();

  return (
    <CustomerForm
      profile={profile}
      defaults={{
        firstName: claims?.given_name,
        lastName: claims?.family_name,
        email: claims?.email,
      }}
      identityLocked={profile?.kycStatus === 'Verified' || profile?.kycStatus === 'Expired'}
      submitLabel={submitLabel}
      onSubmit={async (request) => onSaved?.(await update.mutateAsync(request))}
    />
  );
}
