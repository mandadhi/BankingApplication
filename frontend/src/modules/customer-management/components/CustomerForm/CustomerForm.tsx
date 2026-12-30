import { useState, type FormEvent, type ReactNode } from 'react';
import { errorDetail } from '@/core/http';
import type { CustomerProfile, UpdateProfileRequest } from '../../types/customer';

interface CustomerFormProps {
  /** Current details, or null when registering someone new. */
  readonly profile: CustomerProfile | null;
  /** Starting values for someone new, e.g. from their sign-in. */
  readonly defaults?: Partial<UpdateProfileRequest>;
  /** The bank has verified who this is, so what identifies them cannot be changed here. */
  readonly identityLocked?: boolean;
  readonly submitLabel: string;
  /** Extra fields shown before the details. */
  readonly children?: ReactNode;
  readonly onSubmit: (request: UpdateProfileRequest) => Promise<unknown>;
}

type Fields = Omit<UpdateProfileRequest, 'nationalId'> & { nationalId: string };

const FIELDS: readonly {
  name: keyof Fields;
  label: string;
  type?: string;
  autoComplete?: string;
  full?: boolean;
  identity?: boolean;
}[] = [
  { name: 'firstName', label: 'First name', autoComplete: 'given-name', identity: true },
  { name: 'lastName', label: 'Last name', autoComplete: 'family-name', identity: true },
  { name: 'email', label: 'Email', type: 'email', autoComplete: 'email' },
  { name: 'phone', label: 'Phone', type: 'tel', autoComplete: 'tel' },
  {
    name: 'dateOfBirth',
    label: 'Date of birth',
    type: 'date',
    autoComplete: 'bday',
    identity: true,
  },
  { name: 'occupation', label: 'Occupation', autoComplete: 'organization-title' },
  { name: 'addressLine', label: 'Address', autoComplete: 'street-address', full: true },
  { name: 'city', label: 'City', autoComplete: 'address-level2' },
  { name: 'postalCode', label: 'Postal code', autoComplete: 'postal-code' },
  { name: 'country', label: 'Country', autoComplete: 'country-name' },
];

/** A person's details: used by customers for themselves and by employees for a customer. */
export function CustomerForm({
  profile,
  defaults,
  identityLocked = false,
  submitLabel,
  children,
  onSubmit,
}: CustomerFormProps) {
  const start = (name: keyof UpdateProfileRequest) =>
    name === 'nationalId' ? '' : (profile?.[name] ?? defaults?.[name] ?? '');
  const [values, setValues] = useState<Fields>({
    firstName: start('firstName'),
    lastName: start('lastName'),
    email: start('email'),
    phone: start('phone'),
    dateOfBirth: start('dateOfBirth'),
    addressLine: start('addressLine'),
    city: start('city'),
    postalCode: start('postalCode'),
    country: start('country'),
    occupation: start('occupation'),
    nationalId: '',
  });
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const needsNationalId = profile === null;
  const complete =
    FIELDS.every((f) => values[f.name].trim() !== '') &&
    (!needsNationalId || values.nationalId.trim() !== '');

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError(null);
    setSaving(true);
    try {
      await onSubmit({ ...values, nationalId: values.nationalId.trim() || null });
    } catch (e) {
      setError(errorDetail(e, 'The details could not be saved.'));
    } finally {
      setSaving(false);
    }
  }

  return (
    <form className="stack" onSubmit={(e) => void submit(e)} noValidate>
      {identityLocked && (
        <p className="muted small" style={{ margin: 0 }}>
          Your identity is verified. To change your name, date of birth or government ID, visit a
          branch.
        </p>
      )}
      <div className="form-grid">
        {children}
        {FIELDS.map((field) => (
          <div key={field.name} className={field.full ? 'field field--full' : 'field'}>
            <label htmlFor={`profile-${field.name}`}>{field.label}</label>
            <input
              id={`profile-${field.name}`}
              type={field.type ?? 'text'}
              autoComplete={field.autoComplete}
              value={values[field.name]}
              onChange={(e) => setValues((v) => ({ ...v, [field.name]: e.target.value }))}
              disabled={identityLocked && field.identity}
              required
            />
          </div>
        ))}
        <div className="field">
          <label htmlFor="profile-nationalId">Government ID number</label>
          <input
            id="profile-nationalId"
            value={values.nationalId}
            autoComplete="off"
            onChange={(e) => setValues((v) => ({ ...v, nationalId: e.target.value }))}
            placeholder={profile ? `On file: ${profile.nationalIdMasked}` : ''}
            aria-describedby="nationalId-hint"
            disabled={identityLocked}
            required={needsNationalId}
          />
          <span id="nationalId-hint" className="field-hint">
            {profile
              ? 'Leave blank to keep the number on file.'
              : 'Used to verify your identity. Only the last digits are ever shown.'}
          </span>
        </div>
      </div>
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      <div className="form-actions">
        <button type="submit" className="button" disabled={!complete || saving}>
          {saving ? 'Saving…' : submitLabel}
        </button>
      </div>
    </form>
  );
}
