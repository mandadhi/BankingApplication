import { formatMoney } from '@/shared/lib/formatMoney';
import { formatRate } from '../../lib/fx';
import type { FxQuote } from '../../types/transfer';
import styles from './QuoteSummary.module.css';

/** "You send 250 EUR · They get 270.38 USD · 1 EUR = 1.0815 USD (incl. 0.5% margin)". */
export function QuoteSummary({
  quote,
  stale = false,
}: {
  readonly quote: FxQuote;
  readonly stale?: boolean;
}) {
  return (
    <div
      className={styles.quote}
      aria-live="polite"
      aria-busy={stale || undefined}
      data-stale={stale || undefined}
    >
      <dl className={styles.amounts}>
        <div>
          <dt>You send</dt>
          <dd>{formatMoney(quote.amount, quote.fromCurrency)}</dd>
        </div>
        <div>
          <dt>They get</dt>
          <dd>{formatMoney(quote.convertedAmount, quote.toCurrency)}</dd>
        </div>
      </dl>
      <p className={styles.rate}>
        Rate 1 {quote.fromCurrency} = {formatRate(quote.rate)} {quote.toCurrency}
        {quote.spreadPercent > 0 ? ` (incl. margin ${quote.spreadPercent}%)` : ''}
      </p>
    </div>
  );
}
