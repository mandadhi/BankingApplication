import { render, screen } from '@testing-library/react';
import { ProgressBar } from './ProgressBar';

describe('ProgressBar', () => {
  it('reports progress toward the target accessibly', () => {
    render(<ProgressBar value={15} max={20} label="New accounts" />);
    const bar = screen.getByRole('progressbar', { name: 'New accounts' });
    expect(bar).toHaveAttribute('aria-valuetext', '15 of 20 (75%)');
  });

  it('says when no target is set', () => {
    render(<ProgressBar value={3} max={0} label="Transactions" />);
    expect(screen.getByRole('progressbar')).toHaveAttribute('aria-valuetext', '3, no target set');
  });
});
