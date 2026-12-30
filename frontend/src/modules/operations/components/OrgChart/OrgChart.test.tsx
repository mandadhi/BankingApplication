import { render, screen, within } from '@testing-library/react';
import type { Employee } from '../../types/operations';
import { OrgChart } from './OrgChart';
import { buildOrgTree, type OrgNode } from './tree';

const person = (id: string, manager: string | null, extra: Partial<Employee> = {}): Employee => ({
  subjectId: id,
  fullName: id.toUpperCase(),
  email: `${id}@x.test`,
  role: 'Teller',
  jobTitle: 'Teller',
  branchCode: 'BR001',
  managerSubjectId: manager,
  managerName: null,
  managerJobTitle: null,
  isActive: true,
  ...extra,
});

describe('OrgChart', () => {
  it('puts every employee under their manager', () => {
    render(
      <OrgChart
        employees={[person('b', 'm'), person('m', 'ceo'), person('ceo', null), person('a', 'm')]}
        workingIds={new Set(['a'])}
      />,
    );
    const team = within(screen.getByRole('list', { name: 'Reports to M' }));
    expect(team.getAllByRole('listitem').map((li) => li.textContent)).toEqual([
      'ATeller · BR001Working now',
      'BTeller · BR001',
    ]);
    expect(
      within(screen.getByRole('list', { name: 'Reports to CEO' })).getByText('M'),
    ).toBeInTheDocument();
  });

  it('shows a manager from outside the list by name', () => {
    const [root] = buildOrgTree([
      person('m', 'boss', { managerName: 'Avery', managerJobTitle: 'Head' }),
    ]);
    expect(root).toMatchObject({ name: 'Avery', jobTitle: 'Head', reports: [{ id: 'm' }] });
  });

  it('shows everyone once when the data contains a loop', () => {
    const ids = (nodes: readonly OrgNode[]): string[] =>
      nodes.flatMap((n) => [n.id, ...ids(n.reports)]);
    expect(
      ids(buildOrgTree([person('a', 'c'), person('b', 'a'), person('c', 'b'), person('d', 'd')])),
    ).toEqual(['a', 'b', 'c', 'd']);
  });
});
