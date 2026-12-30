import type { UseQueryResult } from '@tanstack/react-query';
import { useId, type ReactNode } from 'react';
import { errorDetail } from '@/core/http';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';

interface QuerySectionProps<T> {
  readonly heading: string;
  /** What is being loaded, for the messages: "accounts" → "Loading accounts…". */
  readonly what: string;
  readonly query: UseQueryResult<T>;
  readonly actions?: ReactNode;
  readonly children: (data: T) => ReactNode;
}

/** A card that shows one query: loading, error with retry, or the data. */
export function QuerySection<T>({ heading, what, query, actions, children }: QuerySectionProps<T>) {
  const id = useId();
  return (
    <section className="card" aria-labelledby={id}>
      <div className="spread" style={{ marginBlockEnd: 'var(--space-3)' }}>
        <h2 id={id} className="section-title" style={{ margin: 0 }}>
          {heading}
        </h2>
        {actions}
      </div>
      {query.isPending ? (
        <StateMessage state="loading" message={`Loading ${what}…`} />
      ) : query.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(query.error, `Could not load ${what}.`)}
          onRetry={() => void query.refetch()}
        />
      ) : (
        children(query.data)
      )}
    </section>
  );
}
