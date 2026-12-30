import type { ReactNode } from 'react';
import { StatusBadge } from '@/shared/components/StatusBadge/StatusBadge';
import { cx } from '@/shared/lib/classNames';
import { relativeTime } from '@/shared/lib/formatDateTime';
import { humanize } from '@/shared/lib/humanize';
import { PRIORITY_TONES, TASK_STATUS_TONES } from '../../lib/tasks';
import type { WorkTask } from '../../types/operations';
import styles from './TaskCard.module.css';

const TYPE_ICONS: Record<WorkTask['type'], string> = {
  AccountApproval: '▤',
  TransferReview: '⇄',
  General: '✓',
};

interface TaskCardProps {
  readonly task: WorkTask;
  readonly actions?: ReactNode;
  readonly highlight?: boolean;
  readonly showAssignee?: boolean;
}

/** One work item: what it is, its state, how old it is, and the actions the viewer may take. */
export function TaskCard({ task, actions, highlight, showAssignee }: TaskCardProps) {
  return (
    <article className={cx(styles.task, highlight && styles.highlight)} aria-label={task.title}>
      <span className={styles.icon} aria-hidden="true">
        {TYPE_ICONS[task.type]}
      </span>
      <div className={styles.body}>
        <div className={styles.title}>{task.title}</div>
        {task.description && <div className={styles.description}>{task.description}</div>}
        <div className={styles.meta}>
          <StatusBadge label={task.status} tone={TASK_STATUS_TONES[task.status]} />
          {task.priority !== 'Normal' && (
            <StatusBadge label={`${task.priority} priority`} tone={PRIORITY_TONES[task.priority]} />
          )}
          <span>{humanize(task.type)}</span>
          <span>· {task.branchCode}</span>
          {task.startedAtUtc && task.status === 'InProgress' ? (
            <span>· started {relativeTime(task.startedAtUtc)}</span>
          ) : (
            <span>· created {relativeTime(task.createdAtUtc)}</span>
          )}
          {showAssignee && task.assigneeName && <span>· {task.assigneeName}</span>}
        </div>
      </div>
      {actions && <div className={styles.actions}>{actions}</div>}
    </article>
  );
}
