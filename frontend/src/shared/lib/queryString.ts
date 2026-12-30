export type QueryParams = Readonly<Record<string, string | number | boolean | null | undefined>>;

/** `?a=1&b=x`, skipping null, undefined and empty-string values; '' when nothing is left. */
export function buildQueryString(values: QueryParams): string {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(values)) {
    if (value !== null && value !== undefined && value !== '') {
      params.set(key, String(value));
    }
  }
  const query = params.toString();
  return query ? `?${query}` : '';
}
