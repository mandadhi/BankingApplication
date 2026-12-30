import { useState, type FormEvent } from 'react';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { useManagedBanks, useSavePartnerBank } from '../../hooks/useFx';
import type { PartnerBankAdmin } from '../../types/transfer';
import styles from './PartnerBanksPanel.module.css';

const CODE = /^[A-Za-z0-9]{2,11}$/;

/** Administrator: banks customers can send money to. Switching one off hides it from Send money. */
export function PartnerBanksPanel() {
  const banks = useManagedBanks();

  if (banks.isPending) {
    return <StateMessage state="loading" message="Loading partner banks…" />;
  }
  if (banks.isError) {
    return (
      <StateMessage
        state="error"
        message={errorDetail(banks.error, 'Partner banks could not be loaded.')}
        onRetry={() => void banks.refetch()}
      />
    );
  }

  return (
    <div className="stack">
      {banks.data.length === 0 ? (
        <p className="muted">No partner banks yet. Add the first one below.</p>
      ) : (
        <ul className={styles.list}>
          {banks.data.map((bank) => (
            <BankRow key={bank.code} bank={bank} />
          ))}
        </ul>
      )}
      <AddBank existing={banks.data.map((b) => b.code.toUpperCase())} />
    </div>
  );
}

function BankRow({ bank }: { readonly bank: PartnerBankAdmin }) {
  const save = useSavePartnerBank();
  const [name, setName] = useState(bank.name);
  const [error, setError] = useState<string | null>(null);

  async function persist(next: { name: string; isEnabled: boolean }, message: string) {
    setError(null);
    try {
      await save.mutateAsync({ code: bank.code, ...next });
      notifications.success(message);
    } catch (e) {
      setError(errorDetail(e, 'The bank could not be saved.'));
      setName(bank.name);
    }
  }

  return (
    <li className={styles.row}>
      <span className="mono">{bank.code}</span>
      <form
        className={styles.nameForm}
        onSubmit={(e) => {
          e.preventDefault();
          void persist({ name: name.trim(), isEnabled: bank.isEnabled }, `${bank.code} renamed.`);
        }}
      >
        <label htmlFor={`bank-name-${bank.code}`} className="visually-hidden">
          Name of {bank.code}
        </label>
        <input
          id={`bank-name-${bank.code}`}
          value={name}
          maxLength={100}
          onChange={(e) => setName(e.target.value)}
        />
        <button
          type="submit"
          className="button button--small button--secondary"
          disabled={!name.trim() || name.trim() === bank.name || save.isPending}
        >
          Rename
        </button>
      </form>
      <label className={styles.toggle}>
        <input
          type="checkbox"
          role="switch"
          checked={bank.isEnabled}
          disabled={save.isPending}
          onChange={(e) =>
            void persist(
              { name: bank.name, isEnabled: e.target.checked },
              e.target.checked ? `${bank.name} switched on.` : `${bank.name} switched off.`,
            )
          }
        />
        <span>{bank.isEnabled ? 'Customers can send here' : 'Switched off'}</span>
      </label>
      {error && (
        <p className={styles.error} role="alert">
          {error}
        </p>
      )}
    </li>
  );
}

function AddBank({ existing }: { readonly existing: readonly string[] }) {
  const save = useSavePartnerBank();
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [error, setError] = useState<string | null>(null);
  const duplicate = existing.includes(code.toUpperCase());
  const valid = CODE.test(code) && name.trim() !== '' && !duplicate;

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError(null);
    try {
      await save.mutateAsync({ code: code.toUpperCase(), name: name.trim(), isEnabled: true });
      notifications.success(`${name.trim()} added.`);
      setCode('');
      setName('');
    } catch (e) {
      setError(errorDetail(e, 'The bank could not be added.'));
    }
  }

  return (
    <form className={styles.add} onSubmit={(e) => void submit(e)} noValidate>
      <h3 className="section-title">Add a bank</h3>
      <div className={styles.addFields}>
        <div className="field">
          <label htmlFor="new-bank-code">Code</label>
          <input
            id="new-bank-code"
            value={code}
            maxLength={11}
            onChange={(e) => setCode(e.target.value.replace(/[^A-Za-z0-9]/g, '').toUpperCase())}
            aria-describedby="new-bank-code-hint"
            aria-invalid={duplicate ? true : undefined}
          />
          <span id="new-bank-code-hint" className="field-hint">
            {duplicate ? 'A bank with this code already exists.' : '2 to 11 letters or digits.'}
          </span>
        </div>
        <div className="field">
          <label htmlFor="new-bank-name">Name</label>
          <input
            id="new-bank-name"
            value={name}
            maxLength={100}
            onChange={(e) => setName(e.target.value)}
          />
        </div>
        <button type="submit" className="button" disabled={!valid || save.isPending}>
          {save.isPending ? 'Adding…' : 'Add bank'}
        </button>
      </div>
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
    </form>
  );
}
