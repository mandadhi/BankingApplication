import type { WorkTask } from '../types/operations';
import { currentMonth, taskWorkspacePath } from './tasks';

const task = (overrides: Partial<WorkTask>): WorkTask => ({
  taskId: 't1',
  type: 'General',
  title: 'Task',
  description: null,
  branchCode: 'BR001',
  priority: 'Normal',
  status: 'Open',
  relatedResourceId: null,
  assigneeSubjectId: null,
  assigneeName: null,
  createdBy: 'system',
  createdAtUtc: '2026-12-01T10:00:00Z',
  assignedAtUtc: null,
  startedAtUtc: null,
  completedAtUtc: null,
  completedBy: null,
  completionNote: null,
  dueAtUtc: null,
  ...overrides,
});

describe('task helpers', () => {
  it('sends an employee to where the work behind a task is done', () => {
    expect(taskWorkspacePath(task({ type: 'AccountApproval', relatedResourceId: 'a1' }))).toBe(
      '/accounts/applications/a1',
    );
    expect(taskWorkspacePath(task({ type: 'TransferReview', relatedResourceId: 'x' }))).toBe(
      '/money/reviews',
    );
    expect(taskWorkspacePath(task({ type: 'General' }))).toBeNull();
  });

  it('formats the month as yyyy-MM', () => {
    expect(currentMonth(new Date(2026, 0, 5))).toBe('2026-01');
  });
});
