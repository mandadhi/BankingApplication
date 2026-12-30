interface PagerProps {
  readonly page: number;
  readonly totalPages: number;
  readonly onChange: (page: number) => void;
}

export function Pager({ page, totalPages, onChange }: PagerProps) {
  return (
    <nav
      className="row"
      aria-label="Pagination"
      style={{ justifyContent: 'flex-end', marginBlockStart: 'var(--space-3)' }}
    >
      <button
        type="button"
        className="button button--secondary button--small"
        disabled={page <= 1}
        onClick={() => onChange(page - 1)}
      >
        Previous
      </button>
      <span className="small">
        Page {page} of {Math.max(totalPages, 1)}
      </span>
      <button
        type="button"
        className="button button--secondary button--small"
        disabled={page >= totalPages}
        onClick={() => onChange(page + 1)}
      >
        Next
      </button>
    </nav>
  );
}
