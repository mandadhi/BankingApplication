import type { FlowPeriod } from '../types/transaction';

/** Calendar periods in UTC, as the API counts them. Days are `YYYY-MM-DD`. */
const MONTHS: Record<FlowPeriod, number> = { Month: 1, Quarter: 3, Year: 12 };

const iso = (date: Date) => date.toISOString().slice(0, 10);
const utc = (year: number, month: number, day = 1) => new Date(Date.UTC(year, month, day));

/** First and last day of the period that contains `day`. */
export function periodRange(period: FlowPeriod, day: string): { from: string; to: string } {
  const date = new Date(`${day}T00:00:00Z`);
  const size = MONTHS[period];
  const first = Math.floor(date.getUTCMonth() / size) * size;
  return {
    from: iso(utc(date.getUTCFullYear(), first)),
    to: iso(utc(date.getUTCFullYear(), first + size, 0)),
  };
}

/** First day of the period `steps` after (or before) the one that contains `day`. */
export function shiftPeriod(period: FlowPeriod, day: string, steps: number): string {
  const first = new Date(`${periodRange(period, day).from}T00:00:00Z`);
  return iso(utc(first.getUTCFullYear(), first.getUTCMonth() + steps * MONTHS[period]));
}

const format = (day: string, options: Intl.DateTimeFormatOptions) =>
  new Intl.DateTimeFormat(undefined, { ...options, timeZone: 'UTC' }).format(
    new Date(`${day}T00:00:00Z`),
  );

/** `December 2026`, `Q4 2026 (Oct – Dec)` or `2026`. */
export function periodLabel(period: FlowPeriod, day: string): string {
  const { from, to } = periodRange(period, day);
  const year = from.slice(0, 4);
  if (period === 'Year') {
    return year;
  }
  if (period === 'Month') {
    return format(from, { month: 'long', year: 'numeric' });
  }
  const quarter = Math.floor((Number(from.slice(5, 7)) - 1) / 3) + 1;
  const month = (d: string) => format(d, { month: 'short' });
  return `Q${quarter} ${year} (${month(from)} – ${month(to)})`;
}

/** Start of every bar in the period: its days for a month, its months otherwise. */
export function bucketStarts(period: FlowPeriod, day: string): string[] {
  const { from, to } = periodRange(period, day);
  const starts: string[] = [];
  const next = new Date(`${from}T00:00:00Z`);
  while (iso(next) <= to) {
    starts.push(iso(next));
    if (period === 'Month') {
      next.setUTCDate(next.getUTCDate() + 1);
    } else {
      next.setUTCMonth(next.getUTCMonth() + 1);
    }
  }
  return starts;
}

export function bucketLabel(period: FlowPeriod, start: string): string {
  return period === 'Month'
    ? format(start, { month: 'short', day: 'numeric' })
    : format(start, { month: 'short' });
}
