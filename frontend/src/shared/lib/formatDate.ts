const mediumDate = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium' });

/** `2026-01-15T09:00:00Z` → `Jan 15, 2026` (in the user's locale). Invalid input is returned unchanged. */
export function formatDate(iso: string): string {
  const date = new Date(iso);
  return Number.isNaN(date.getTime()) ? iso : mediumDate.format(date);
}
