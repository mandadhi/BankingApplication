import { render, screen } from '@testing-library/react';
import { QuoteSummary } from './QuoteSummary';

describe('QuoteSummary', () => {
  it('shows both amounts, the rate and the margin', () => {
    render(
      <QuoteSummary
        quote={{
          fromCurrency: 'EUR',
          toCurrency: 'USD',
          amount: 250,
          midRate: 1.0869565,
          rate: 1.0815217,
          convertedAmount: 270.38,
          spreadPercent: 0.5,
          asOfUtc: '2026-12-21T08:00:00Z',
        }}
      />,
    );
    expect(screen.getByText('You send').nextSibling).toHaveTextContent('250.00');
    expect(screen.getByText('They get').nextSibling).toHaveTextContent('270.38');
    expect(
      screen.getByText(/Rate 1 EUR = 1\.0815 USD \(incl\. margin 0\.5%\)/),
    ).toBeInTheDocument();
  });

  it('omits the margin note when there is none', () => {
    render(
      <QuoteSummary
        quote={{
          fromCurrency: 'USD',
          toCurrency: 'INR',
          amount: 10,
          midRate: 83,
          rate: 83,
          convertedAmount: 830,
          spreadPercent: 0,
          asOfUtc: '2026-12-21T08:00:00Z',
        }}
      />,
    );
    expect(screen.getByText('Rate 1 USD = 83.0000 INR')).toBeInTheDocument();
  });
});
