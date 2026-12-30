import { useState } from 'react';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { KpiTile } from '@/shared/components/KpiTile/KpiTile';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { relativeTime } from '@/shared/lib/formatDateTime';
import { OrgChart } from '../../components/OrgChart/OrgChart';
import { TaskCard } from '../../components/TaskCard/TaskCard';
import { useEmployees, useTaskActions, useTeam } from '../../hooks/useOperations';
import type { TeamMember, WorkTask } from '../../types/operations';
import { CreateTaskForm } from './CreateTaskForm';
import styles from './TeamPage.module.css';

/**
 * Manager's live team board: who is working on what right now, their load, and the unassigned work to hand out.
 * Refreshes every few seconds, so an employee starting or finishing a task shows up without reloading.
 */
export function TeamPage() {
  const team = useTeam();
  const actions = useTaskActions();
  const employees = useEmployees();
  const [creating, setCreating] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function assign(task: WorkTask, assignee: string) {
    if (!assignee) {
      return;
    }
    setError(null);
    try {
      await actions.assign.mutateAsync({ task, assignee });
      notifications.success('Task assigned.');
    } catch (e) {
      setError(errorDetail(e, 'The task could not be assigned.'));
    }
  }

  if (team.isPending) {
    return <StateMessage state="loading" message="Loading your team…" />;
  }
  if (team.isError) {
    return (
      <StateMessage
        state="error"
        message={errorDetail(team.error, 'The team board could not be loaded.')}
        onRetry={() => void team.refetch()}
      />
    );
  }

  const { members, unassigned, inProgressCount, completedToday } = team.data;
  const idle = members.filter((m) => !m.currentTask).length;

  return (
    <>
      <PageHeader
        heading="Team"
        description="Who is doing what right now. Updates live as your team picks up and finishes work."
        actions={
          <button type="button" className="button" onClick={() => setCreating((open) => !open)}>
            {creating ? 'Close' : 'New task'}
          </button>
        }
      />

      <section
        className="grid-auto"
        aria-label="Team summary"
        style={{ marginBlockEnd: 'var(--space-5)' }}
      >
        <KpiTile label="Team members" value={members.length} icon="👥" tone="primary" />
        <KpiTile
          label="Working now"
          value={inProgressCount}
          hint={`${idle} available`}
          icon="▶"
          tone="success"
        />
        <KpiTile label="Unassigned tasks" value={unassigned.length} icon="⏳" tone="warning" />
        <KpiTile label="Completed today" value={completedToday} icon="✓" />
      </section>

      {creating && (
        <CreateTaskForm
          members={members}
          onDone={() => setCreating(false)}
          create={(request) => actions.create.mutateAsync(request)}
        />
      )}

      {error && (
        <p className="form-error" role="alert" style={{ marginBlockEnd: 'var(--space-4)' }}>
          {error}
        </p>
      )}

      <section
        className="card"
        aria-labelledby="org-heading"
        style={{ marginBlockEnd: 'var(--space-6)' }}
      >
        <h2 id="org-heading" className="section-title">
          Who reports to whom
        </h2>
        {employees.isPending ? (
          <StateMessage state="loading" message="Loading the organization chart…" />
        ) : employees.isError ? (
          <StateMessage
            state="error"
            message={errorDetail(employees.error, 'The organization chart could not be loaded.')}
            onRetry={() => void employees.refetch()}
          />
        ) : (
          <OrgChart
            employees={employees.data}
            workingIds={new Set(members.filter((m) => m.currentTask).map((m) => m.subjectId))}
          />
        )}
      </section>

      <h2 className="section-title">What everyone is working on</h2>
      {members.length === 0 ? (
        <StateMessage state="empty" message="No employees report to you yet." />
      ) : (
        <ul className={styles.members}>
          {members.map((member) => (
            <MemberCard key={member.subjectId} member={member} />
          ))}
        </ul>
      )}

      <h2 className="section-title" style={{ marginBlockStart: 'var(--space-6)' }}>
        Unassigned work ({unassigned.length})
      </h2>
      {unassigned.length === 0 ? (
        <StateMessage state="empty" message="Every task has an owner." />
      ) : (
        <div className="stack">
          {unassigned.map((task) => (
            <TaskCard
              key={task.taskId}
              task={task}
              actions={
                <>
                  <label htmlFor={`assign-${task.taskId}`} className="visually-hidden">
                    Assign {task.title} to
                  </label>
                  <select
                    id={`assign-${task.taskId}`}
                    defaultValue=""
                    disabled={actions.assign.isPending}
                    onChange={(e) => void assign(task, e.target.value)}
                    style={{ inlineSize: 'auto' }}
                  >
                    <option value="" disabled>
                      Assign to…
                    </option>
                    {members
                      .filter((m) => m.branchCode === task.branchCode)
                      .map((m) => (
                        <option key={m.subjectId} value={m.subjectId}>
                          {m.fullName}
                          {m.currentTask ? ' (busy)' : ''}
                        </option>
                      ))}
                  </select>
                </>
              }
            />
          ))}
        </div>
      )}
    </>
  );
}

function MemberCard({ member }: { readonly member: TeamMember }) {
  const initials = member.fullName
    .split(' ')
    .map((part) => part[0])
    .join('')
    .slice(0, 2)
    .toUpperCase();
  const task = member.currentTask;
  return (
    <li className={styles.member} aria-label={member.fullName}>
      <div className={styles.memberHead}>
        <span className={styles.avatar} aria-hidden="true">
          {initials}
        </span>
        <div>
          <div className={styles.memberName}>{member.fullName}</div>
          <div className="muted small">
            {member.jobTitle} · {member.branchCode}
          </div>
        </div>
        <span className={task ? styles.busy : styles.idle}>{task ? 'Working' : 'Available'}</span>
      </div>
      <div className={styles.now}>
        {task ? (
          <>
            <span className="muted small">Working on</span>
            <strong>{task.title}</strong>
            <span className="muted small">started {relativeTime(task.startedAtUtc)}</span>
          </>
        ) : (
          <span className="muted small">No task in progress</span>
        )}
      </div>
      <dl className={styles.stats}>
        <div>
          <dt>Assigned</dt>
          <dd>{member.assignedCount}</dd>
        </div>
        <div>
          <dt>Done today</dt>
          <dd>{member.completedToday}</dd>
        </div>
        <div>
          <dt>Last active</dt>
          <dd>{relativeTime(member.lastActivityAtUtc) || '—'}</dd>
        </div>
      </dl>
    </li>
  );
}
