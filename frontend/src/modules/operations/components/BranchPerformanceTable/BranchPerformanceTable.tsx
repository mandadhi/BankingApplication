import { ProgressBar } from '@/shared/components/ProgressBar/ProgressBar';
import type { BranchPerformance } from '../../types/operations';

/** Targets versus actuals per branch for one month. */
export function BranchPerformanceTable({ rows }: { readonly rows: readonly BranchPerformance[] }) {
  return (
    <div className="table-wrap">
      <table className="table">
        <caption className="visually-hidden">Branch performance against targets</caption>
        <thead>
          <tr>
            <th scope="col">Branch</th>
            <th scope="col">New accounts vs target</th>
            <th scope="col">Transactions vs target</th>
            <th scope="col">Employees</th>
            <th scope="col">Open tasks</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr key={row.branchCode}>
              <td>
                <strong>{row.branchName}</strong>
                <div className="muted small">{row.branchCode}</div>
              </td>
              <td style={{ minInlineSize: '14rem' }}>
                <ProgressBar
                  value={row.newAccounts}
                  max={row.newAccountsTarget}
                  label={`${row.branchName} new accounts`}
                />
              </td>
              <td style={{ minInlineSize: '14rem' }}>
                <ProgressBar
                  value={row.transactions}
                  max={row.transactionsTarget}
                  label={`${row.branchName} transactions`}
                />
              </td>
              <td>{row.employees}</td>
              <td>{row.openTasks}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
