import { useState, type FormEvent } from 'react';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { useSetMailingAddress } from '../../hooks/useCustomers';
import type { CustomerProfile, PostalAddress } from '../../types/customer';

const EMPTY: PostalAddress = { addressLine: '', city: '', postalCode: '', country: '' };
const FIELDS: readonly [keyof PostalAddress, string][] = [
  ['addressLine', 'Address'],
  ['city', 'City'],
  ['postalCode', 'Postal code'],
  ['country', 'Country'],
];

/** Where the bank sends letters, when that is not the residential address. */
export function MailingAddressForm({ profile }: { readonly profile: CustomerProfile }) {
  const save = useSetMailingAddress(profile.customerId);
  const [different, setDifferent] = useState(Boolean(profile.mailingAddress));
  const [values, setValues] = useState<PostalAddress>(profile.mailingAddress ?? EMPTY);
  const [error, setError] = useState<string | null>(null);
  const complete = !different || FIELDS.every(([name]) => values[name].trim() !== '');

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError(null);
    try {
      await save.mutateAsync(different ? values : null);
      notifications.success('The mailing address was saved.');
    } catch (e) {
      setError(errorDetail(e, 'The mailing address could not be saved.'));
    }
  }

  return (
    <form
      className="card stack"
      aria-labelledby="mailing-heading"
      onSubmit={(e) => void submit(e)}
      noValidate
    >
      <h2 id="mailing-heading" className="section-title">
        Mailing address
      </h2>
      <label className="row">
        <input
          type="checkbox"
          checked={different}
          onChange={(e) => setDifferent(e.target.checked)}
        />
        Send letters to a different address
      </label>
      {different && (
        <div className="form-grid">
          {FIELDS.map(([name, label]) => (
            <div key={name} className={name === 'addressLine' ? 'field field--full' : 'field'}>
              <label htmlFor={`mailing-${name}`}>{label}</label>
              <input
                id={`mailing-${name}`}
                value={values[name]}
                onChange={(e) => setValues((v) => ({ ...v, [name]: e.target.value }))}
                required
              />
            </div>
          ))}
        </div>
      )}
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      <div className="form-actions">
        <button
          type="submit"
          className="button button--secondary"
          disabled={!complete || save.isPending || (!different && !profile.mailingAddress)}
        >
          {save.isPending ? 'Saving…' : 'Save mailing address'}
        </button>
      </div>
    </form>
  );
}
