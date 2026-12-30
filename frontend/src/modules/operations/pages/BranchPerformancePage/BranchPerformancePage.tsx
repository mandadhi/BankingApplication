import { useState } from 'react';
import { errorDetail } from '@/core/http';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { BranchPerformanceTable } from '../../components/BranchPerformanceTable/BranchPerformanceTable';
import { useBranchPerformance } from '../../hooks/useOperations';
import { currentMonth } from '../../lib/tasks';

/** Branch manager: this month's results against the targets set by the bank. */
export function BranchPerformancePage() {
  const [month, setMonth] = useState(currentMonth());
  const performance = useBranchPerformance(month);

  return (
    <>
      <PageHeader
        heading="Branch performance"
        description="New accounts and transactions against this month's targets."
        actions={
          <div className="field">
            <label htmlFor="performance-month" className="visually-hidden">
              Month
            </label>
            <input
              id="performance-month"
              type="month"
              value={month}
              onChange={(e) => e.target.value && setMonth(e.target.value)}
            />
          </div>
        }
      />
      {performance.isPending ? (
        <StateMessage state="loading" message="Loading performance…" />
      ) : performance.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(performance.error, 'Performance could not be loaded.')}
          onRetry={() => void performance.refetch()}
        />
      ) : performance.data.length === 0 ? (
        <StateMessage state="empty" message="No branches in your scope." />
      ) : (
        <BranchPerformanceTable rows={performance.data} />
      )}
    </>
  );
}
