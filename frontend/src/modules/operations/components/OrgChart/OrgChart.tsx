import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { cx } from '@/shared/lib/classNames';
import type { Employee } from '../../types/operations';
import styles from './OrgChart.module.css';
import { buildOrgTree, type OrgNode } from './tree';

interface OrgChartProps {
  readonly employees: readonly Employee[];
  /** Employees with a task in progress. */
  readonly workingIds: ReadonlySet<string>;
}

/** Reporting lines from the top down: each person sits under the manager they report to. */
export function OrgChart({ employees, workingIds }: OrgChartProps) {
  if (employees.length === 0) {
    return <StateMessage state="empty" message="No employees to show." />;
  }
  return (
    <div className={styles.scroll} tabIndex={0} role="region" aria-label="Organization chart">
      <ul className={styles.root}>
        {buildOrgTree(employees).map((node) => (
          <Branch key={node.id} node={node} workingIds={workingIds} isTop />
        ))}
      </ul>
    </div>
  );
}

function Branch({
  node,
  workingIds,
  isTop = false,
}: {
  readonly node: OrgNode;
  readonly workingIds: ReadonlySet<string>;
  readonly isTop?: boolean;
}) {
  const reports = node.reports.length;
  // A team without managers of its own is stacked, so a bank with many teams still fits the page.
  const stacked = !isTop && node.reports.every((child) => child.reports.length === 0);
  return (
    <li className={styles.branch}>
      <div
        className={cx(
          styles.person,
          reports > 0 && styles.manager,
          !node.isActive && styles.inactive,
        )}
      >
        <span className={styles.name}>{node.name}</span>
        <span className="muted small">
          {[node.jobTitle, node.branchCode].filter(Boolean).join(' · ')}
        </span>
        {!node.isActive && <span className="small">Inactive</span>}
        {workingIds.has(node.id) && <span className={styles.working}>Working now</span>}
        {reports > 0 && (
          <span className="small">
            {reports === 1 ? '1 direct report' : `${reports} direct reports`}
          </span>
        )}
      </div>
      {reports > 0 && (
        <ul
          className={stacked ? styles.team : styles.reports}
          aria-label={`Reports to ${node.name}`}
        >
          {node.reports.map((child) => (
            <Branch key={child.id} node={child} workingIds={workingIds} />
          ))}
        </ul>
      )}
    </li>
  );
}
