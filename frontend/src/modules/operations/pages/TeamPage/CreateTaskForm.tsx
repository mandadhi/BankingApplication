import { useState, type FormEvent } from 'react';
import { useCurrentUser } from '@/core/auth';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { useBranches } from '../../hooks/useOperations';
import type { CreateTaskRequest, TaskPriority, TeamMember, WorkTask } from '../../types/operations';

interface CreateTaskFormProps {
  readonly members: readonly TeamMember[];
  readonly create: (request: CreateTaskRequest) => Promise<WorkTask>;
  readonly onDone: () => void;
}

/** Manager creates a general task for the branch, optionally assigning it straight away. */
export function CreateTaskForm({ members, create, onDone }: CreateTaskFormProps) {
  const { data: user } = useCurrentUser();
  const branches = useBranches();
  const branchOptions =
    user && !user.scope.isGlobal
      ? user.scope.branchCodes
      : (branches.data?.map((b) => b.code) ?? []);

  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [branchCode, setBranchCode] = useState('');
  const [priority, setPriority] = useState<TaskPriority>('Normal');
  const [assignee, setAssignee] = useState('');
  const [due, setDue] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const branch = branchCode || branchOptions[0] || '';

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError(null);
    setBusy(true);
    try {
      await create({
        title: title.trim(),
        description: description.trim() || null,
        branchCode: branch,
        priority,
        assigneeSubjectId: assignee || null,
        dueAtUtc: due ? new Date(due).toISOString() : null,
      });
      notifications.success('Task created.');
      onDone();
    } catch (e) {
      setError(errorDetail(e, 'The task could not be created.'));
    } finally {
      setBusy(false);
    }
  }

  return (
    <form
      className="card stack"
      style={{ marginBlockEnd: 'var(--space-5)' }}
      onSubmit={(e) => void submit(e)}
      aria-labelledby="new-task-heading"
    >
      <h2 id="new-task-heading" className="section-title">
        New task
      </h2>
      <div className="form-grid">
        <div className="field field--full">
          <label htmlFor="task-title">Title</label>
          <input
            id="task-title"
            value={title}
            onChange={(e) => setTitle(e.target.value)}
            required
            maxLength={200}
          />
        </div>
        <div className="field field--full">
          <label htmlFor="task-description">Description</label>
          <textarea
            id="task-description"
            rows={2}
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            maxLength={1000}
          />
        </div>
        <div className="field">
          <label htmlFor="task-branch">Branch</label>
          <select id="task-branch" value={branch} onChange={(e) => setBranchCode(e.target.value)}>
            {branchOptions.map((code) => (
              <option key={code} value={code}>
                {code}
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="task-priority">Priority</label>
          <select
            id="task-priority"
            value={priority}
            onChange={(e) => setPriority(e.target.value as TaskPriority)}
          >
            <option value="Low">Low</option>
            <option value="Normal">Normal</option>
            <option value="High">High</option>
          </select>
        </div>
        <div className="field">
          <label htmlFor="task-assignee">Assign to</label>
          <select id="task-assignee" value={assignee} onChange={(e) => setAssignee(e.target.value)}>
            <option value="">Leave unassigned</option>
            {members
              .filter((m) => m.branchCode === branch)
              .map((m) => (
                <option key={m.subjectId} value={m.subjectId}>
                  {m.fullName}
                </option>
              ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="task-due">Due</label>
          <input
            id="task-due"
            type="datetime-local"
            value={due}
            onChange={(e) => setDue(e.target.value)}
          />
        </div>
      </div>
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      <div className="form-actions">
        <button type="button" className="button button--secondary" onClick={onDone}>
          Cancel
        </button>
        <button type="submit" className="button" disabled={busy || !title.trim() || !branch}>
          {busy ? 'Creating…' : 'Create task'}
        </button>
      </div>
    </form>
  );
}
