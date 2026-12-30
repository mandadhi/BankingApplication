/** Currencies the bank holds accounts in. */
export const CURRENCIES = ['USD', 'EUR', 'GBP', 'INR'] as const;
export type Currency = (typeof CURRENCIES)[number];

/**
 * The contract's formula: `rate = (unitsPerBase[to] / unitsPerBase[from]) × (1 − spreadPercent / 100)`.
 * Same currency: rate 1, no margin. The API's quote is authoritative; this is for previews only.
 */
export function crossRate(
  fromUnitsPerBase: number,
  toUnitsPerBase: number,
  spreadPercent: number,
  sameCurrency = false,
): number {
  if (sameCurrency) {
    return 1;
  }
  return (toUnitsPerBase / fromUnitsPerBase) * (1 - spreadPercent / 100);
}

/** Converted amount, rounded down to cents (as the API does). */
export function convertAmount(amount: number, rate: number): number {
  return Math.floor(amount * rate * 100 + 1e-6) / 100;
}

/** `1.081521…` → `1.0815`; large rates keep fewer decimals (`88.7955`). */
export function formatRate(rate: number): string {
  return rate.toLocaleString(undefined, { minimumFractionDigits: 4, maximumFractionDigits: 4 });
}
