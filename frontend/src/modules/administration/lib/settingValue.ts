import type { Setting } from '../types/settings';

/** `"10000"` (Decimal, unit "account currency") → `10,000 account currency`; Boolean → On/Off. */
export function displayValue(setting: Pick<Setting, 'type' | 'unit'>, value: string): string {
  if (setting.type === 'Boolean') {
    return value === 'true' ? 'On' : 'Off';
  }
  const n = Number(value);
  const text = Number.isFinite(n)
    ? n.toLocaleString(undefined, { maximumFractionDigits: 4 })
    : value;
  if (!setting.unit) {
    return text;
  }
  return setting.unit === '%' ? `${text}%` : `${text} ${setting.unit}`;
}

/** Client-side check before saving; the API validates again. Returns an error message or null. */
export function validateNumber(
  setting: Pick<Setting, 'type' | 'min' | 'max'>,
  raw: string,
): string | null {
  const value = raw.trim();
  if (value === '') {
    return 'Enter a value.';
  }
  const n = Number(value);
  if (!Number.isFinite(n)) {
    return 'Enter a number.';
  }
  if (setting.type === 'Integer' && !Number.isInteger(n)) {
    return 'Enter a whole number.';
  }
  if (setting.min !== null && n < setting.min) {
    return `Enter ${setting.min.toLocaleString()} or more.`;
  }
  if (setting.max !== null && n > setting.max) {
    return `Enter ${setting.max.toLocaleString()} or less.`;
  }
  return null;
}

/** Numeric strings compare by value: "10000" equals "10000.00". */
export function sameValue(setting: Pick<Setting, 'type'>, a: string, b: string): boolean {
  if (setting.type === 'Boolean') {
    return a.toLowerCase() === b.toLowerCase();
  }
  return Number(a) === Number(b);
}
