import { useState } from 'react';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { useBranches, useSaveTarget, useTargets } from '../../hooks/useOperations';
import { currentMonth } from '../../lib/tasks';
import type { Branch, BranchTarget } from '../../types/operations';

/** Bank admin sets each branch's monthly targets; managers and insights measure against them. */
export function TargetsPage() {
  const [month, setMonth] = useState(currentMonth());
  const branches = useBranches();
  const targets = useTargets(month);

  const loading = branches.isPending || targets.isPending;
  const failed = branches.isError || targets.isError;

  return (
    <>
      <PageHeader
        heading="Targets"
        description="Monthly targets per branch for new accounts and transactions."
        actions={
          <div className="field">
            <label htmlFor="targets-month" className="visually-hidden">
              Month
            </label>
            <input
              id="targets-month"
              type="month"
              value={month}
              onChange={(e) => e.target.value && setMonth(e.target.value)}
            />
          </div>
        }
      />
      {loading ? (
        <StateMessage state="loading" message="Loading targets…" />
      ) : failed ? (
        <StateMessage
          state="error"
          message={errorDetail(branches.error ?? targets.error, 'Targets could not be loaded.')}
          onRetry={() => {
            void branches.refetch();
            void targets.refetch();
          }}
        />
      ) : (
        <div className="table-wrap">
          <table className="table">
            <caption className="visually-hidden">Targets for {month}</caption>
            <thead>
              <tr>
                <th scope="col">Branch</th>
                <th scope="col">New accounts</th>
                <th scope="col">Transactions</th>
                <th scope="col">
                  <span className="visually-hidden">Actions</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {(branches.data ?? []).map((branch) => (
                <TargetRow
                  key={`${branch.code}-${month}`}
                  branch={branch}
                  month={month}
                  target={targets.data?.find((t) => t.branchCode === branch.code)}
                />
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  );
}

function TargetRow({
  branch,
  month,
  target,
}: {
  readonly branch: Branch;
  readonly month: string;
  readonly target: BranchTarget | undefined;
}) {
  const save = useSaveTarget();
  const [accounts, setAccounts] = useState(String(target?.newAccountsTarget ?? 0));
  const [transactions, setTransactions] = useState(String(target?.transactionsTarget ?? 0));
  const [error, setError] = useState<string | null>(null);
  const dirty =
    Number(accounts) !== (target?.newAccountsTarget ?? 0) ||
    Number(transactions) !== (target?.transactionsTarget ?? 0);

  async function submit() {
    setError(null);
    try {
      await save.mutateAsync({
        branchCode: branch.code,
        month,
        newAccountsTarget: Number(accounts),
        transactionsTarget: Number(transactions),
      });
      notifications.success(`Targets saved for ${branch.name}.`);
    } catch (e) {
      setError(errorDetail(e, 'Targets could not be saved.'));
    }
  }

  return (
    <tr>
      <td>
        <strong>{branch.name}</strong>
        <div className="muted small">
          {branch.code} · {branch.city}
        </div>
        {error && (
          <div className="small" role="alert" style={{ color: 'var(--color-danger)' }}>
            {error}
          </div>
        )}
      </td>
      <td>
        <label htmlFor={`acc-${branch.code}`} className="visually-hidden">
          New accounts target for {branch.name}
        </label>
        <input
          id={`acc-${branch.code}`}
          type="number"
          min={0}
          value={accounts}
          onChange={(e) => setAccounts(e.target.value)}
          style={{ inlineSize: '8rem' }}
        />
      </td>
      <td>
        <label htmlFor={`txn-${branch.code}`} className="visually-hidden">
          Transactions target for {branch.name}
        </label>
        <input
          id={`txn-${branch.code}`}
          type="number"
          min={0}
          value={transactions}
          onChange={(e) => setTransactions(e.target.value)}
          style={{ inlineSize: '8rem' }}
        />
      </td>
      <td>
        <button
          type="button"
          className="button button--small"
          disabled={!dirty || save.isPending || Number(accounts) < 0 || Number(transactions) < 0}
          onClick={() => void submit()}
        >
          Save
        </button>
      </td>
    </tr>
  );
}
