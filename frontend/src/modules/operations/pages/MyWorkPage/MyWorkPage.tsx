import { useState } from 'react';
import { useNavigate } from 'react-router';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { KpiTile } from '@/shared/components/KpiTile/KpiTile';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { relativeTime } from '@/shared/lib/formatDateTime';
import { TaskCard } from '../../components/TaskCard/TaskCard';
import { useMyWork, useTaskActions } from '../../hooks/useOperations';
import { taskWorkspacePath } from '../../lib/tasks';
import type { WorkTask } from '../../types/operations';
import styles from './MyWorkPage.module.css';

/**
 * The employee's work queue: what they are doing now, what is assigned to them and what is waiting in their
 * branch. Starting a task tells the manager's team board what this employee is working on.
 */
export function MyWorkPage() {
  const navigate = useNavigate();
  const work = useMyWork();
  const actions = useTaskActions();
  const [note, setNote] = useState('');
  const [error, setError] = useState<string | null>(null);
  const busy =
    actions.claim.isPending ||
    actions.start.isPending ||
    actions.release.isPending ||
    actions.complete.isPending;

  async function run(action: () => Promise<unknown>, success?: string) {
    setError(null);
    try {
      await action();
      if (success) {
        notifications.success(success);
      }
    } catch (e) {
      setError(errorDetail(e, 'The task could not be updated.'));
    }
  }

  async function startAndOpen(task: WorkTask) {
    await run(async () => {
      if (task.status === 'Open') {
        await actions.claim.mutateAsync(task);
      }
      await actions.start.mutateAsync(task);
      const path = taskWorkspacePath(task);
      if (path) {
        await navigate(path);
      }
    });
  }

  if (work.isPending) {
    return <StateMessage state="loading" message="Loading your work…" />;
  }
  if (work.isError) {
    return (
      <StateMessage
        state="error"
        message={errorDetail(work.error, 'Your work queue could not be loaded.')}
        onRetry={() => void work.refetch()}
      />
    );
  }

  const { current, assigned, available, completedToday } = work.data;
  const queued = assigned.filter((t) => t.taskId !== current?.taskId);

  return (
    <>
      <PageHeader
        heading="My work"
        description="Your current task, your queue and the work waiting in your branch. Updates live."
      />

      <section
        className="grid-auto"
        aria-label="Today"
        style={{ marginBlockEnd: 'var(--space-5)' }}
      >
        <KpiTile label="In progress" value={current ? 1 : 0} icon="▶" tone="success" />
        <KpiTile label="Assigned to me" value={assigned.length} icon="☰" tone="primary" />
        <KpiTile label="Waiting in branch" value={available.length} icon="⏳" tone="warning" />
        <KpiTile label="Completed today" value={completedToday} icon="✓" />
      </section>

      {error && (
        <p className="form-error" role="alert" style={{ marginBlockEnd: 'var(--space-4)' }}>
          {error}
        </p>
      )}

      <section className={`card ${styles.current}`} aria-labelledby="current-heading">
        <h2 id="current-heading" className="section-title">
          Working on now
        </h2>
        {current ? (
          <div className="stack">
            <TaskCard
              task={current}
              highlight
              actions={
                taskWorkspacePath(current) && (
                  <button
                    type="button"
                    className="button"
                    onClick={() => void navigate(taskWorkspacePath(current)!)}
                  >
                    Open
                  </button>
                )
              }
            />
            <div className={styles.complete}>
              <label htmlFor="completion-note" className="visually-hidden">
                Completion note
              </label>
              <input
                id="completion-note"
                placeholder="Optional note for your manager"
                value={note}
                onChange={(e) => setNote(e.target.value)}
              />
              <button
                type="button"
                className="button button--success"
                disabled={busy}
                onClick={() =>
                  void run(async () => {
                    await actions.complete.mutateAsync({
                      task: current,
                      note: note.trim() || null,
                    });
                    setNote('');
                  }, 'Task completed.')
                }
              >
                Mark complete
              </button>
              <button
                type="button"
                className="button button--secondary"
                disabled={busy}
                onClick={() =>
                  void run(() => actions.release.mutateAsync(current), 'Task released.')
                }
              >
                Release
              </button>
            </div>
            <p className="muted small" style={{ margin: 0 }}>
              Started {relativeTime(current.startedAtUtc)}. Approving or rejecting the related item
              completes the task automatically.
            </p>
          </div>
        ) : (
          <StateMessage
            state="empty"
            message="Nothing in progress. Start a task from your queue below."
          />
        )}
      </section>

      <div className="grid-2" style={{ marginBlockStart: 'var(--space-5)' }}>
        <section className="stack" aria-labelledby="assigned-heading">
          <h2 id="assigned-heading" className="section-title">
            Assigned to me ({queued.length})
          </h2>
          {queued.length === 0 ? (
            <StateMessage state="empty" message="No other tasks assigned to you." />
          ) : (
            queued.map((task) => (
              <TaskCard
                key={task.taskId}
                task={task}
                actions={
                  <>
                    <button
                      type="button"
                      className="button button--small"
                      disabled={busy}
                      onClick={() => void startAndOpen(task)}
                    >
                      Start
                    </button>
                    <button
                      type="button"
                      className="button button--secondary button--small"
                      disabled={busy}
                      onClick={() => void run(() => actions.release.mutateAsync(task))}
                    >
                      Release
                    </button>
                  </>
                }
              />
            ))
          )}
        </section>

        <section className="stack" aria-labelledby="available-heading">
          <h2 id="available-heading" className="section-title">
            Waiting in my branch ({available.length})
          </h2>
          {available.length === 0 ? (
            <StateMessage state="empty" message="The branch queue is clear." />
          ) : (
            available.map((task) => (
              <TaskCard
                key={task.taskId}
                task={task}
                actions={
                  <>
                    <button
                      type="button"
                      className="button button--small"
                      disabled={busy}
                      onClick={() => void startAndOpen(task)}
                    >
                      Start
                    </button>
                    <button
                      type="button"
                      className="button button--secondary button--small"
                      disabled={busy}
                      onClick={() =>
                        void run(() => actions.claim.mutateAsync(task), 'Task claimed.')
                      }
                    >
                      Claim
                    </button>
                  </>
                }
              />
            ))
          )}
        </section>
      </div>
    </>
  );
}
