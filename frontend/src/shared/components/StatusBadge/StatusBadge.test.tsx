import { render, screen } from '@testing-library/react';
import { StatusBadge } from './StatusBadge';

describe('StatusBadge', () => {
  it('renders a humanized label with the tone', () => {
    render(<StatusBadge label="PendingApproval" tone="warning" />);

    const badge = screen.getByText('Pending approval');
    expect(badge).toHaveAttribute('data-tone', 'warning');
  });
});
