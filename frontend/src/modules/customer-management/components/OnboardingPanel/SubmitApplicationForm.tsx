import { useState } from 'react';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { useBranches } from '@/modules/operations';
import { useSubmitApplication } from '../../hooks/useCustomers';

interface SubmitApplicationFormProps {
  /** Null when customers apply for themselves. */
  readonly customerId: string | null;
  /** Limits the choice to these branches; null offers all of them. */
  readonly branchCodes?: readonly string[] | null;
}

/** Sends the application to a branch. The API checks that the documents are there. */
export function SubmitApplicationForm({
  customerId,
  branchCodes = null,
}: SubmitApplicationFormProps) {
  const branches = useBranches();
  const submit = useSubmitApplication(customerId);
  const [chosen, setChosen] = useState('');
  const [error, setError] = useState<string | null>(null);
  const options = (branches.data ?? []).filter((b) => !branchCodes || branchCodes.includes(b.code));
  const branchCode = chosen || options[0]?.code || '';

  async function send() {
    setError(null);
    try {
      await submit.mutateAsync(branchCode);
      notifications.success('Application submitted.');
    } catch (e) {
      setError(errorDetail(e, 'The application could not be submitted.'));
    }
  }

  return (
    <div className="stack">
      <div className="field" style={{ maxInlineSize: '24rem' }}>
        <label htmlFor="application-branch">Branch</label>
        <select
          id="application-branch"
          value={branchCode}
          onChange={(e) => setChosen(e.target.value)}
        >
          {options.map((b) => (
            <option key={b.code} value={b.code}>
              {b.name} ({b.city})
            </option>
          ))}
        </select>
      </div>
      {(error ?? branches.isError) && (
        <p className="form-error" role="alert">
          {error ?? errorDetail(branches.error, 'Branches could not be loaded.')}
        </p>
      )}
      <div className="form-actions">
        <button
          type="button"
          className="button"
          disabled={!branchCode || submit.isPending}
          onClick={() => void send()}
        >
          {submit.isPending ? 'Submitting…' : 'Submit application'}
        </button>
      </div>
    </div>
  );
}
