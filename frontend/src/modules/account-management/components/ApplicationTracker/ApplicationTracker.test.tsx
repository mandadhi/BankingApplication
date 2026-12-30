import { render, screen } from '@testing-library/react';
import { ApplicationTracker } from './ApplicationTracker';

describe('ApplicationTracker', () => {
  it('shows a pending application as under review, in plain language', () => {
    render(
      <ApplicationTracker
        status="PendingApproval"
        submittedAtUtc="2026-12-01T10:00:00Z"
        decidedAtUtc={null}
      />,
    );
    expect(screen.getByText('Under review')).toBeInTheDocument();
    expect(screen.getByText('In progress')).toBeInTheDocument();
    expect(screen.queryByText(/pending approval/i)).toBeNull();
  });

  it('shows a rejected application as declined', () => {
    render(
      <ApplicationTracker
        status="Rejected"
        submittedAtUtc="2026-12-01T10:00:00Z"
        decidedAtUtc="2026-12-02T10:00:00Z"
      />,
    );
    expect(screen.getByText('Declined')).toBeInTheDocument();
  });
});
