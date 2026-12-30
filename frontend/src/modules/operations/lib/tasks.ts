import type { BadgeTone } from '@/shared/components/StatusBadge/StatusBadge';
import type { TaskPriority, TaskStatus, WorkTask } from '../types/operations';

export const TASK_STATUS_TONES: Record<TaskStatus, BadgeTone> = {
  Open: 'warning',
  Assigned: 'info',
  InProgress: 'success',
  Completed: 'neutral',
  Cancelled: 'neutral',
};

export const PRIORITY_TONES: Record<TaskPriority, BadgeTone> = {
  Low: 'neutral',
  Normal: 'info',
  High: 'danger',
};

/** Where an employee does the work behind a task, or null for general tasks. */
export function taskWorkspacePath(task: WorkTask): string | null {
  if (task.type === 'AccountApproval' && task.relatedResourceId) {
    return `/accounts/applications/${task.relatedResourceId}`;
  }
  if (task.type === 'TransferReview') {
    return '/money/reviews';
  }
  return null;
}

/** `yyyy-MM` for the current month in the user's time zone. */
export function currentMonth(now: Date = new Date()): string {
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}`;
}
