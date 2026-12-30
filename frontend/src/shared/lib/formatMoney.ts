/** `1234.5, 'USD'` → `$1,234.50` (in the user's locale). Unknown currency codes fall back to `1,234.50 XYZ`. */
export function formatMoney(amount: number, currency: string): string {
  try {
    return new Intl.NumberFormat(undefined, { style: 'currency', currency }).format(amount);
  } catch {
    return `${amount.toFixed(2)} ${currency}`;
  }
}
