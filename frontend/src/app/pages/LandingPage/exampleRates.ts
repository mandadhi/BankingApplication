import { convertAmount, crossRate, type Currency } from '@/modules/fund-transfer';

/**
 * Illustrative rates for the public page only (the API's seeded sample values). Signed-in customers see the
 * bank's current rate, set by the administrator, before they confirm a transfer.
 */
export const EXAMPLE_UNITS_PER_USD: Readonly<Record<Currency, number>> = {
  USD: 1,
  EUR: 0.92,
  GBP: 0.79,
  INR: 83,
};

export const EXAMPLE_MARGIN_PERCENT = 0.5;

export function exampleQuote(amount: number, from: Currency, to: Currency) {
  const rate = crossRate(
    EXAMPLE_UNITS_PER_USD[from],
    EXAMPLE_UNITS_PER_USD[to],
    EXAMPLE_MARGIN_PERCENT,
    from === to,
  );
  return {
    rate,
    received: convertAmount(amount, rate),
    margin: from === to ? 0 : EXAMPLE_MARGIN_PERCENT,
  };
}
