import { errorDetail } from '@/core/http';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { StatusBadge } from '@/shared/components/StatusBadge/StatusBadge';
import { humanize } from '@/shared/lib/humanize';
import { useEmployees } from '../../hooks/useOperations';

/** Staff directory within the viewer's scope. */
export function EmployeesPage() {
  const employees = useEmployees();

  return (
    <>
      <PageHeader heading="Employees" description="Bank staff, their roles and branches." />
      {employees.isPending ? (
        <StateMessage state="loading" message="Loading employees…" />
      ) : employees.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(employees.error, 'Employees could not be loaded.')}
          onRetry={() => void employees.refetch()}
        />
      ) : employees.data.length === 0 ? (
        <StateMessage state="empty" message="No employees found." />
      ) : (
        <div className="table-wrap">
          <table className="table">
            <caption className="visually-hidden">Employees</caption>
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col">Role</th>
                <th scope="col">Branch</th>
                <th scope="col">Email</th>
                <th scope="col">Reports to</th>
                <th scope="col">Status</th>
              </tr>
            </thead>
            <tbody>
              {employees.data.map((e) => (
                <tr key={e.subjectId}>
                  <td>
                    <strong>{e.fullName}</strong>
                    <div className="muted small">{e.jobTitle}</div>
                  </td>
                  <td>{humanize(e.role)}</td>
                  <td>{e.branchCode}</td>
                  <td>{e.email}</td>
                  <td>{e.managerName ?? e.managerSubjectId ?? '—'}</td>
                  <td>
                    <StatusBadge
                      label={e.isActive ? 'Active' : 'Inactive'}
                      tone={e.isActive ? 'success' : 'neutral'}
                    />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  );
}
