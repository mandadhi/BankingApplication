import { useState } from 'react';
import { Link } from 'react-router';
import { errorDetail } from '@/core/http';
import { useEmployees } from '@/modules/operations';
import { KpiTile } from '@/shared/components/KpiTile/KpiTile';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { StatusBadge, type BadgeTone } from '@/shared/components/StatusBadge/StatusBadge';
import { formatDateTime } from '@/shared/lib/formatDateTime';
import { humanize } from '@/shared/lib/humanize';
import { useAuditEntries, useAuditSummary } from '../../api/auditApi';
import { actionLabel } from '../../lib/actionLabel';
import {
  AUDIT_OUTCOMES,
  type AuditFilter,
  type AuditOutcome,
  type AuditSummary,
} from '../../types/audit';

const NO_FILTER: AuditFilter = {
  outcome: null,
  actor: null,
  from: null,
  to: null,
  page: 1,
  pageSize: 25,
};

const OUTCOMES: Record<AuditOutcome, { tone: BadgeTone; key: keyof AuditSummary; hint: string }> = {
  Succeeded: { tone: 'success', key: 'succeeded', hint: 'Allowed and completed' },
  Failed: { tone: 'warning', key: 'failed', hint: 'Allowed, but refused by a rule or an error' },
  Denied: { tone: 'danger', key: 'denied', hint: 'Tried without permission' },
};

/** The auditor's home: what the job is, and who did what in the bank. Nothing here can be changed. */
export function AuditPage() {
  const [filter, setFilter] = useState<AuditFilter>(NO_FILTER);
  const entries = useAuditEntries(filter);
  const summary = useAuditSummary(filter.from, filter.to);
  const employees = useEmployees();
  const names = new Map(employees.data?.map((e) => [e.subjectId, e.fullName]));
  const totalPages = entries.data?.totalPages ?? 0;
  const change = (next: Partial<AuditFilter>) => setFilter((f) => ({ ...f, page: 1, ...next }));

  return (
    <>
      <PageHeader
        heading="Audit"
        description="Check that everyone in the bank followed the rules."
      />

      <section className="card" style={{ marginBlockEnd: 'var(--space-5)' }}>
        <h2 className="section-title">What an auditor does</h2>
        <p>
          An auditor is an independent checker. You can look at everything in the bank but change
          nothing, so the people who approve accounts and move money are checked by someone who
          cannot do either.
        </p>
        <ul style={{ margin: 0, paddingInlineStart: 'var(--space-5)' }}>
          <li>
            Look for <strong>denied</strong> actions below: someone tried something their role does
            not allow.
          </li>
          <li>
            Follow money in <Link to="/transactions">Transactions</Link>: open one to see its ledger
            entries, who made it and whether it was reversed.
          </li>
          <li>
            Check in <Link to="/accounts">Accounts</Link> who opened, approved, froze or closed an
            account, and why.
          </li>
          <li>
            Review the bank&apos;s limits and rules in <Link to="/admin/settings">Settings</Link>.
          </li>
        </ul>
      </section>

      {summary.data && (
        <section
          className="grid-auto"
          aria-label="Recorded actions"
          style={{ marginBlockEnd: 'var(--space-5)' }}
        >
          {AUDIT_OUTCOMES.map((o) => (
            <KpiTile
              key={o}
              label={o}
              value={summary.data[OUTCOMES[o].key]}
              hint={OUTCOMES[o].hint}
              tone={
                summary.data[OUTCOMES[o].key] > 0
                  ? (OUTCOMES[o].tone as 'success' | 'warning' | 'danger')
                  : 'neutral'
              }
            />
          ))}
        </section>
      )}

      <h2 className="section-title">Who did what</h2>
      <div className="row" style={{ marginBlockEnd: 'var(--space-4)' }}>
        <div className="field">
          <label htmlFor="audit-outcome">Outcome</label>
          <select
            id="audit-outcome"
            value={filter.outcome ?? ''}
            onChange={(e) => change({ outcome: (e.target.value || null) as AuditOutcome | null })}
          >
            <option value="">All outcomes</option>
            {AUDIT_OUTCOMES.map((o) => (
              <option key={o}>{o}</option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="audit-actor">Employee</label>
          <select
            id="audit-actor"
            value={filter.actor ?? ''}
            onChange={(e) => change({ actor: e.target.value || null })}
          >
            <option value="">Everyone, customers included</option>
            {employees.data?.map((e) => (
              <option key={e.subjectId} value={e.subjectId}>
                {e.fullName} ({humanize(e.role)})
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="audit-from">From (UTC)</label>
          <input
            id="audit-from"
            type="date"
            max={filter.to ?? undefined}
            value={filter.from ?? ''}
            onChange={(e) => change({ from: e.target.value || null })}
          />
        </div>
        <div className="field">
          <label htmlFor="audit-to">To (UTC)</label>
          <input
            id="audit-to"
            type="date"
            min={filter.from ?? undefined}
            value={filter.to ?? ''}
            onChange={(e) => change({ to: e.target.value || null })}
          />
        </div>
      </div>

      {entries.isPending ? (
        <StateMessage state="loading" message="Loading the audit trail…" />
      ) : entries.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(entries.error, 'The audit trail could not be loaded.')}
          onRetry={() => void entries.refetch()}
        />
      ) : entries.data.items.length === 0 ? (
        <StateMessage state="empty" message="No recorded actions match." />
      ) : (
        <>
          <div className="table-wrap">
            <table className="table">
              <caption className="visually-hidden">Recorded actions, newest first</caption>
              <thead>
                <tr>
                  <th scope="col">When</th>
                  <th scope="col">Who</th>
                  <th scope="col">Action</th>
                  <th scope="col">Outcome</th>
                  <th scope="col">Record</th>
                </tr>
              </thead>
              <tbody>
                {entries.data.items.map((e) => (
                  <tr key={e.id}>
                    <td>{formatDateTime(e.occurredOnUtc)}</td>
                    <td>{e.actor ? (names.get(e.actor) ?? e.actor) : 'Not signed in'}</td>
                    <td>
                      {actionLabel(e.action)}
                      <div className="muted small">{humanize(e.module)}</div>
                    </td>
                    <td>
                      <StatusBadge label={e.outcome} tone={OUTCOMES[e.outcome].tone} />
                      {e.failureReason && <div className="muted small">{e.failureReason}</div>}
                    </td>
                    <td className="mono small">{e.resourceId ?? '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <nav
            className="row"
            aria-label="Pagination"
            style={{ justifyContent: 'flex-end', marginBlockStart: 'var(--space-3)' }}
          >
            <button
              type="button"
              className="button button--secondary button--small"
              disabled={filter.page <= 1}
              onClick={() => change({ page: filter.page - 1 })}
            >
              Newer
            </button>
            <span className="small">
              Page {filter.page} of {totalPages}
            </span>
            <button
              type="button"
              className="button button--secondary button--small"
              disabled={filter.page >= totalPages}
              onClick={() => change({ page: filter.page + 1 })}
            >
              Older
            </button>
          </nav>
        </>
      )}
    </>
  );
}
